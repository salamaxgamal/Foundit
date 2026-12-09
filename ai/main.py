from __future__ import annotations

import asyncio
import json
import os
import re
from contextlib import asynccontextmanager
from dataclasses import asdict
from pathlib import Path

from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from PIL import Image, UnidentifiedImageError
from starlette.concurrency import run_in_threadpool

from matcher import ImageMatcher
from semantic import Comparison, ReportRanker


MODEL_NAME = "clip-ViT-B-32"
INDEX_BASE = Path(os.getenv("FAISS_INDEX_PATH", "/data/faiss/foundit"))
UPLOADS_PATH = Path(os.getenv("MATCH_UPLOADS_PATH", "/app/uploads"))
MAX_IMAGE_BYTES = 5 * 1024 * 1024
MAX_IMAGE_PIXELS = 20_000_000
MAX_ITEM_IMAGES = 8
Image.MAX_IMAGE_PIXELS = MAX_IMAGE_PIXELS


def validate_image(contents: bytes) -> bytes:
    if not contents or len(contents) > MAX_IMAGE_BYTES:
        raise HTTPException(status_code=413, detail="Each image must be at most 5 MB.")
    try:
        with Image.open(__import__("io").BytesIO(contents)) as image:
            if image.format not in {"JPEG", "PNG", "WEBP"}:
                raise HTTPException(status_code=415, detail="Only JPG, PNG, and WEBP are supported.")
            if image.width * image.height > MAX_IMAGE_PIXELS:
                raise HTTPException(status_code=413, detail="Image dimensions are too large.")
            image.load()
    except HTTPException:
        raise
    except (UnidentifiedImageError, OSError, Image.DecompressionBombError) as exc:
        raise HTTPException(status_code=400, detail="The uploaded file is not a valid image.") from exc
    return contents


@asynccontextmanager
async def lifespan(app: FastAPI):
    INDEX_BASE.parent.mkdir(parents=True, exist_ok=True)
    UPLOADS_PATH.mkdir(parents=True, exist_ok=True)
    matcher = await run_in_threadpool(ImageMatcher, model_name=MODEL_NAME)
    faiss_path = Path(str(INDEX_BASE) + ".faiss")
    metadata_path = Path(str(INDEX_BASE) + ".json")
    if faiss_path.exists() and metadata_path.exists():
        await run_in_threadpool(matcher.load, INDEX_BASE)
    app.state.ranker = await run_in_threadpool(ReportRanker, matcher.embedder)
    app.state.matcher = matcher
    app.state.lock = asyncio.Lock()
    yield
    app.state.matcher = None


app = FastAPI(title="Foundit visual matching", version="1.0.0", lifespan=lifespan)


@app.get("/healthz")
async def healthz():
    ready = getattr(app.state, "matcher", None) is not None
    if not ready:
        raise HTTPException(status_code=503, detail="CLIP model is still loading.")
    return {"status": "ready", "model": MODEL_NAME, "textModel": app.state.ranker.model_id, "vectors": len(app.state.matcher.store)}


@app.post("/items/{item_id}")
async def add_item(
    item_id: str,
    images: list[UploadFile] = File(...),
    refs: str | None = Form(default=None),
):
    if not images:
        raise HTTPException(status_code=400, detail="At least one image is required.")
    if len(images) > MAX_ITEM_IMAGES:
        raise HTTPException(status_code=400, detail=f"A report can have at most {MAX_ITEM_IMAGES} images.")

    raw_images: list[bytes] = []
    for image in images:
        content = await image.read(MAX_IMAGE_BYTES + 1)
        raw_images.append(validate_image(content))

    try:
        refs_list = json.loads(refs) if refs else [f"{item_id}#{i}" for i in range(len(raw_images))]
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=400, detail="Image references must be a JSON list.") from exc
    if not isinstance(refs_list, list) or len(refs_list) != len(raw_images):
        raise HTTPException(status_code=400, detail="The image reference count must match the uploaded image count.")
    filenames = []
    for ref in refs_list:
        filename = Path(str(ref)).name
        if not re.fullmatch(r"[0-9a-f]{32}\.(?:jpg|png|webp)", filename):
            raise HTTPException(status_code=400, detail="Image references must be valid stored photo names.")
        filenames.append(filename)

    matcher: ImageMatcher = app.state.matcher
    async with app.state.lock:
        try:
            for filename, content in zip(filenames, raw_images):
                await run_in_threadpool((UPLOADS_PATH / filename).write_bytes, content)
        except OSError as exc:
            raise HTTPException(status_code=503, detail="Could not persist item photos for matching.") from exc
        await run_in_threadpool(matcher.remove_item, item_id)
        await run_in_threadpool(matcher.add_item, item_id, raw_images, [str(ref) for ref in refs_list])
        await run_in_threadpool(matcher.save, INDEX_BASE)
        return {"item_id": str(item_id), "images_indexed": len(raw_images), "vectors": len(matcher.store)}


@app.delete("/items/{item_id}")
async def delete_item(item_id: str):
    matcher: ImageMatcher = app.state.matcher
    async with app.state.lock:
        removed = await run_in_threadpool(matcher.remove_item, item_id)
        await run_in_threadpool(matcher.save, INDEX_BASE)
        return {"item_id": str(item_id), "vectors_removed": removed}


@app.post("/search")
async def search(
    image: UploadFile = File(...),
    top_k: int = Form(default=10),
    min_percent: float = Form(default=40.0),
):
    content = validate_image(await image.read(MAX_IMAGE_BYTES + 1))
    matcher: ImageMatcher = app.state.matcher
    async with app.state.lock:
        matches = await run_in_threadpool(
            matcher.search,
            content,
            max(1, min(top_k, 30)),
            max(0.0, min(min_percent, 100.0)),
        )
        return [asdict(match) for match in matches]

@app.post("/compare")
async def compare(comparison: Comparison):
    async with app.state.lock:
        return await run_in_threadpool(app.state.ranker.rank, comparison)
