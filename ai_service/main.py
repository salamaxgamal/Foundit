from __future__ import annotations

import asyncio
import io
import json
import logging
import os
import re
import threading
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Any

import torch
import torch.nn.functional as F
from fastapi import FastAPI, HTTPException, Request
from PIL import Image, UnidentifiedImageError
from qdrant_client import QdrantClient, models
from starlette.datastructures import UploadFile
from transformers import AutoProcessor, CLIPModel


MODEL_ID = os.getenv("CLIP_MODEL_ID", "openai/clip-vit-base-patch32")
COLLECTION_NAME = os.getenv("FINDIT_QDRANT_COLLECTION", "findit_image_embeddings")
QDRANT_URL = os.getenv("FINDIT_QDRANT_URL", "").strip()
QDRANT_API_KEY = os.getenv("FINDIT_QDRANT_API_KEY") or None
QDRANT_PATH = Path(
    os.getenv("FINDIT_QDRANT_PATH", str(Path(__file__).resolve().parent / "data" / "qdrant"))
).expanduser()
MAX_IMAGE_BYTES = 5 * 1024 * 1024
MAX_QUERY_IMAGES = 3
MAX_INDEX_IMAGES = 8
MAX_RESULTS_PER_IMAGE = 250
MAX_MATCH_RESULTS = 100
MAX_IMAGE_PIXELS = 20_000_000
ALLOWED_REPORT_TYPES = {"lost", "found"}
ALLOWED_REPORT_STATUSES = {"active", "matched", "returned", "closed"}
Image.MAX_IMAGE_PIXELS = MAX_IMAGE_PIXELS


def load_model() -> tuple[CLIPModel, Any, torch.device]:
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    processor = AutoProcessor.from_pretrained(MODEL_ID)
    model = CLIPModel.from_pretrained(MODEL_ID)
    model.to(device)
    model.eval()
    return model, processor, device


def connect_vector_store(vector_size: int) -> QdrantClient:
    if QDRANT_URL:
        client = QdrantClient(url=QDRANT_URL, api_key=QDRANT_API_KEY, timeout=10)
    else:
        QDRANT_PATH.mkdir(parents=True, exist_ok=True)
        # Local Qdrant calls are serialized by vector_store_lock.
        client = QdrantClient(path=str(QDRANT_PATH), force_disable_check_same_thread=True)

    if not client.collection_exists(COLLECTION_NAME):
        client.create_collection(
            collection_name=COLLECTION_NAME,
            vectors_config=models.VectorParams(size=vector_size, distance=models.Distance.COSINE),
        )
    else:
        collection = client.get_collection(COLLECTION_NAME)
        vector_config = collection.config.params.vectors
        if getattr(vector_config, "size", None) != vector_size:
            client.close()
            raise RuntimeError(
                f"Qdrant collection {COLLECTION_NAME!r} uses a different vector size. "
                "Back up and rebuild the collection for the configured CLIP model."
            )

    if QDRANT_URL:
        payload_schema = client.get_collection(COLLECTION_NAME).payload_schema or {}
        for field_name, field_schema in (
            ("report_type", models.PayloadSchemaType.KEYWORD),
            ("report_status", models.PayloadSchemaType.KEYWORD),
            ("report_id", models.PayloadSchemaType.INTEGER),
            ("embedding_model", models.PayloadSchemaType.KEYWORD),
        ):
            if field_name not in payload_schema:
                client.create_payload_index(
                    collection_name=COLLECTION_NAME,
                    field_name=field_name,
                    field_schema=field_schema,
                    wait=True,
                )
    return client


@asynccontextmanager
async def lifespan(app: FastAPI):
    app.state.model, app.state.processor, app.state.device = await asyncio.to_thread(load_model)
    app.state.inference_lock = threading.Lock()
    app.state.vector_store_lock = threading.RLock()
    app.state.qdrant = await asyncio.to_thread(connect_vector_store, app.state.model.config.projection_dim)
    try:
        yield
    finally:
        app.state.model = None
        app.state.processor = None
        app.state.qdrant.close()
        app.state.qdrant = None


app = FastAPI(title="FindIt visual matching service", version="2.0.0", lifespan=lifespan)


@app.get("/health")
async def health() -> dict[str, str]:
    model_loaded = getattr(app.state, "model", None) is not None
    qdrant = getattr(app.state, "qdrant", None)
    if not model_loaded or qdrant is None:
        raise HTTPException(status_code=503, detail="AI model or vector database is not ready")

    def check_vector_store() -> None:
        with app.state.vector_store_lock:
            qdrant.get_collection(COLLECTION_NAME)

    try:
        await asyncio.to_thread(check_vector_store)
    except Exception as exc:
        raise HTTPException(status_code=503, detail="Qdrant is unavailable") from exc
    return {"status": "ready", "model": MODEL_ID, "vector_store": "qdrant"}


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


def uploaded_fields(form: Any, prefix: str) -> list[tuple[int, UploadFile]]:
    fields: list[tuple[int, UploadFile]] = []
    for key, value in form.multi_items():
        match = re.fullmatch(rf"{re.escape(prefix)}_(\d+)", key)
        if match and isinstance(value, UploadFile):
            fields.append((int(match.group(1)), value))
    fields.sort(key=lambda entry: entry[0])
    if [index for index, _ in fields] != list(range(len(fields))):
        raise HTTPException(status_code=400, detail=f"Image fields for {prefix} must be numbered from zero")
    return fields


def parse_json_list(raw_value: Any, label: str) -> list[Any]:
    try:
        value = json.loads(str(raw_value or "[]"))
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=400, detail=f"Invalid {label}") from exc
    if not isinstance(value, list):
        raise HTTPException(status_code=400, detail=f"{label} must be a list")
    return value


def valid_positive_int(value: Any) -> bool:
    return type(value) is int and value > 0


def validate_image_metadata(metadata: Any) -> dict[str, Any]:
    if not isinstance(metadata, dict):
        raise HTTPException(status_code=400, detail="Each image needs metadata")
    image_id = metadata.get("image_id")
    report_id = metadata.get("report_id")
    report_type = metadata.get("report_type")
    report_status = metadata.get("report_status", "active")
    if not valid_positive_int(image_id) or not valid_positive_int(report_id):
        raise HTTPException(status_code=400, detail="Image and report identifiers must be positive integers")
    if report_type not in ALLOWED_REPORT_TYPES:
        raise HTTPException(status_code=400, detail="Report type must be lost or found")
    if report_status not in ALLOWED_REPORT_STATUSES:
        raise HTTPException(status_code=400, detail="Invalid report status")
    return {
        "image_id": image_id,
        "report_id": report_id,
        "report_type": report_type,
        "report_status": report_status,
        "embedding_model": MODEL_ID,
    }


def embed_and_upsert(images: list[Image.Image], metadata: list[dict[str, Any]]) -> list[list[float]]:
    model = app.state.model
    if model is None:
        raise RuntimeError("Model is not ready")
    with app.state.inference_lock:
        vectors = image_embeddings(images, model, app.state.processor, app.state.device)
    vector_values = vectors.tolist()
    points = [
        models.PointStruct(id=item["image_id"], vector=vector, payload=item)
        for item, vector in zip(metadata, vector_values)
    ]
    with app.state.vector_store_lock:
        app.state.qdrant.upsert(collection_name=COLLECTION_NAME, points=points, wait=True)
    return vector_values


@app.post("/index")
async def index_images(request: Request) -> dict[str, Any]:
    form = await request.form()
    image_fields = uploaded_fields(form, "image")
    metadata = [validate_image_metadata(item) for item in parse_json_list(form.get("images"), "image metadata")]
    if not 1 <= len(image_fields) <= MAX_INDEX_IMAGES:
        raise HTTPException(status_code=400, detail=f"Send between 1 and {MAX_INDEX_IMAGES} images")
    if len(image_fields) != len(metadata):
        raise HTTPException(status_code=400, detail="Image metadata does not match uploaded images")
    if len({item["image_id"] for item in metadata}) != len(metadata):
        raise HTTPException(status_code=400, detail="Image identifiers must be unique in each request")

    images = [await read_image(upload) for _, upload in image_fields]
    try:
        await asyncio.to_thread(embed_and_upsert, images, metadata)
    except Exception as exc:
        logging.exception("Could not index images in Qdrant")
        raise HTTPException(status_code=503, detail="Could not save image vectors to Qdrant") from exc
    return {"indexed": len(images), "vector_store": "qdrant", "model": MODEL_ID}


@app.post("/match")
async def match_reports(request: Request) -> dict[str, Any]:
    form = await request.form()
    query_fields = uploaded_fields(form, "query")
    image_ids = parse_json_list(form.get("image_ids"), "image identifiers")
    try:
        report_id = int(str(form.get("report_id", "")))
    except ValueError as exc:
        raise HTTPException(status_code=400, detail="Invalid report identifier") from exc
    report_type = str(form.get("report_type", ""))
    report_status = str(form.get("report_status", "active"))
    if not valid_positive_int(report_id):
        raise HTTPException(status_code=400, detail="Report identifier must be positive")
    if report_type not in ALLOWED_REPORT_TYPES:
        raise HTTPException(status_code=400, detail="Report type must be lost or found")
    if report_status not in ALLOWED_REPORT_STATUSES:
        raise HTTPException(status_code=400, detail="Invalid report status")
    if not 1 <= len(query_fields) <= MAX_QUERY_IMAGES:
        raise HTTPException(status_code=400, detail="Send between 1 and 3 query images")
    if len(image_ids) != len(query_fields) or any(not valid_positive_int(image_id) for image_id in image_ids):
        raise HTTPException(status_code=400, detail="Image identifiers do not match query images")

    query_images = [await read_image(upload) for _, upload in query_fields]
    metadata = [
        {
            "image_id": image_id,
            "report_id": report_id,
            "report_type": report_type,
            "report_status": report_status,
            "embedding_model": MODEL_ID,
        }
        for image_id in image_ids
    ]
    candidate_type = "found" if report_type == "lost" else "lost"

    def index_and_search() -> list[dict[str, float | int]]:
        query_vectors = embed_and_upsert(query_images, metadata)
        search_filter = models.Filter(
            must=[
                models.FieldCondition(key="report_type", match=models.MatchValue(value=candidate_type)),
                models.FieldCondition(
                    key="report_status",
                    match=models.MatchAny(any=["active", "matched"]),
                ),
                models.FieldCondition(key="embedding_model", match=models.MatchValue(value=MODEL_ID)),
            ],
            must_not=[
                models.FieldCondition(key="report_id", match=models.MatchValue(value=report_id))
            ],
        )
        report_scores: dict[int, float] = {}
        with app.state.vector_store_lock:
            for vector in query_vectors:
                results = app.state.qdrant.query_points(
                    collection_name=COLLECTION_NAME,
                    query=vector,
                    query_filter=search_filter,
                    limit=MAX_RESULTS_PER_IMAGE,
                    with_payload=True,
                ).points
                for point in results:
                    payload = point.payload or {}
                    candidate_id = payload.get("report_id")
                    if not valid_positive_int(candidate_id):
                        continue
                    score = max(0.0, min(1.0, float(point.score))) * 100.0
                    report_scores[candidate_id] = max(report_scores.get(candidate_id, 0.0), score)
        return [
            {"report_id": candidate_id, "similarity_score": round(score, 2)}
            for candidate_id, score in sorted(report_scores.items(), key=lambda item: item[1], reverse=True)[
                :MAX_MATCH_RESULTS
            ]
        ]

    try:
        matches = await asyncio.to_thread(index_and_search)
    except Exception as exc:
        logging.exception("Qdrant image matching failed")
        raise HTTPException(status_code=503, detail="Image matching is unavailable") from exc
    return {"model": MODEL_ID, "vector_store": "qdrant", "matches": matches}
