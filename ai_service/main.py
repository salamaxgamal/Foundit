from __future__ import annotations

import asyncio
import io
import json
import os
import re
import threading
from contextlib import asynccontextmanager
from typing import Any

import torch
import torch.nn.functional as F
from fastapi import FastAPI, HTTPException, Request
from PIL import Image, UnidentifiedImageError
from starlette.datastructures import UploadFile
from transformers import AutoProcessor, CLIPModel


MODEL_ID = os.getenv("CLIP_MODEL_ID", "openai/clip-vit-base-patch32")
MAX_IMAGE_BYTES = 5 * 1024 * 1024
MAX_QUERY_IMAGES = 3
MAX_CANDIDATES = 25
MAX_IMAGE_PIXELS = 20_000_000
Image.MAX_IMAGE_PIXELS = MAX_IMAGE_PIXELS


def load_model() -> tuple[CLIPModel, Any, torch.device]:
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    processor = AutoProcessor.from_pretrained(MODEL_ID)
    model = CLIPModel.from_pretrained(MODEL_ID)
    model.to(device)
    model.eval()
    return model, processor, device


@asynccontextmanager
async def lifespan(app: FastAPI):
    app.state.model, app.state.processor, app.state.device = await asyncio.to_thread(load_model)
    app.state.inference_lock = threading.Lock()
    yield
    app.state.model = None
    app.state.processor = None


app = FastAPI(title="FindIt visual matching service", version="1.0.0", lifespan=lifespan)


@app.get("/health")
async def health() -> dict[str, str]:
    model_loaded = getattr(app.state, "model", None) is not None
    if not model_loaded:
        raise HTTPException(status_code=503, detail="Model is loading")
    return {"status": "ready", "model": MODEL_ID}


async def read_image(upload: UploadFile) -> Image.Image:
    contents = await upload.read(MAX_IMAGE_BYTES + 1)
    if not contents or len(contents) > MAX_IMAGE_BYTES:
        raise HTTPException(status_code=413, detail="Each image must be at most 5 MB")

    try:
        with Image.open(io.BytesIO(contents)) as image:
            if image.format not in {"JPEG", "PNG", "WEBP"}:
                raise HTTPException(status_code=415, detail="Only JPG, PNG, and WEBP images are supported")
            if image.width * image.height > MAX_IMAGE_PIXELS:
                raise HTTPException(status_code=413, detail="Image dimensions are too large")
            image.load()
            return image.convert("RGB")
    except (UnidentifiedImageError, OSError, Image.DecompressionBombError) as exc:
        raise HTTPException(status_code=400, detail="The uploaded file is not a valid image") from exc


def image_embeddings(images: list[Image.Image], model: CLIPModel, processor: Any, device: torch.device) -> torch.Tensor:
    vectors: list[torch.Tensor] = []
    with torch.inference_mode():
        for start in range(0, len(images), 8):
            batch = processor(images=images[start : start + 8], return_tensors="pt")
            pixel_values = batch["pixel_values"].to(device)
            vision_output = model.vision_model(pixel_values=pixel_values)
            projected = model.visual_projection(vision_output.pooler_output)
            vectors.append(F.normalize(projected, p=2, dim=-1).cpu())
    return torch.cat(vectors, dim=0)


@app.post("/match")
async def match_reports(request: Request) -> dict[str, Any]:
    form = await request.form()
    query_fields: list[tuple[int, UploadFile]] = []
    candidate_fields: list[tuple[int, UploadFile]] = []

    for key, value in form.multi_items():
        if not isinstance(value, UploadFile):
            continue
        query_match = re.fullmatch(r"query_(\d+)", key)
        candidate_match = re.fullmatch(r"candidate_(\d+)", key)
        if query_match:
            query_fields.append((int(query_match.group(1)), value))
        elif candidate_match:
            candidate_fields.append((int(candidate_match.group(1)), value))

    query_fields.sort(key=lambda entry: entry[0])
    candidate_fields.sort(key=lambda entry: entry[0])
    try:
        candidate_report_ids = json.loads(str(form.get("candidate_report_ids", "[]")))
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=400, detail="Invalid candidate report identifiers") from exc

    if not 1 <= len(query_fields) <= MAX_QUERY_IMAGES:
        raise HTTPException(status_code=400, detail="Send between 1 and 3 query images")
    if not 1 <= len(candidate_fields) <= MAX_CANDIDATES:
        raise HTTPException(status_code=400, detail="Send between 1 and 25 candidate images")
    if len(candidate_report_ids) != len(candidate_fields):
        raise HTTPException(status_code=400, detail="Candidate identifiers do not match candidate images")
    if any(not isinstance(report_id, int) or report_id < 1 for report_id in candidate_report_ids):
        raise HTTPException(status_code=400, detail="Candidate report identifiers must be positive integers")

    query_images = [await read_image(upload) for _, upload in query_fields]
    candidate_images = [await read_image(upload) for _, upload in candidate_fields]
    model = app.state.model
    if model is None:
        raise HTTPException(status_code=503, detail="Model is not ready")

    def calculate() -> list[dict[str, float | int]]:
        with app.state.inference_lock:
            embeddings = image_embeddings(
                query_images + candidate_images,
                model,
                app.state.processor,
                app.state.device,
            )
        query_vectors = embeddings[: len(query_images)]
        candidate_vectors = embeddings[len(query_images) :]
        cosine_scores = query_vectors @ candidate_vectors.T
        per_image_scores = cosine_scores.max(dim=0).values.tolist()
        report_scores: dict[int, float] = {}
        for report_id, cosine in zip(candidate_report_ids, per_image_scores):
            # This is a cosine-based similarity score, not a calibrated probability.
            score = max(0.0, min(1.0, float(cosine))) * 100.0
            report_scores[report_id] = max(report_scores.get(report_id, 0.0), score)
        return [
            {"report_id": report_id, "similarity_score": round(score, 2)}
            for report_id, score in sorted(report_scores.items(), key=lambda item: item[1], reverse=True)
        ]

    matches = await asyncio.to_thread(calculate)
    return {"model": MODEL_ID, "matches": matches}
