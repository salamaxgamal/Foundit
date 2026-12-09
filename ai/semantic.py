"""Rank lost/found pairs using multilingual descriptions and optional CLIP image evidence."""
import os
import re
from functools import lru_cache
from pathlib import Path
import numpy as np
from pydantic import BaseModel, Field
from sentence_transformers import SentenceTransformer


class ReportEvidence(BaseModel):
    id: int
    description: str = Field(max_length=4500)
    title: str = Field(max_length=150)
    location: str = Field(max_length=255)
    photos: list[str] = Field(max_length=8)


class Comparison(BaseModel):
    source: ReportEvidence
    candidates: list[ReportEvidence] = Field(max_length=64)


class ReportRanker:
    def __init__(self, image_embedder):
        self.model_id = os.getenv("TEXT_MODEL_ID", "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2")
        self.model = SentenceTransformer(self.model_id, device="cpu", trust_remote_code=False)
        self.image_embedder = image_embedder
        self.uploads = Path(os.getenv("MATCH_UPLOADS_PATH", "/data/uploads"))
        self.minimum = float(os.getenv("TEXT_MATCH_THRESHOLD", "0.55"))
        self.minimum_visual = float(os.getenv("IMAGE_MATCH_THRESHOLD", "0.65"))
        self.last_image_pairs = 0
        self.last_visual_suggestions = 0
        if not 0 <= self.minimum <= 1:
            raise ValueError("TEXT_MATCH_THRESHOLD must be between 0 and 1")
        if not 0 <= self.minimum_visual <= 1:
            raise ValueError("IMAGE_MATCH_THRESHOLD must be between 0 and 1")

    @lru_cache(maxsize=3072)
    def text_vector(self, text):
        return self.model.encode(text, normalize_embeddings=True, show_progress_bar=False)

    @lru_cache(maxsize=512)
    def photo_vector(self, filename):
        if not re.fullmatch(r"[0-9a-f]{32}\.(?:jpg|png|webp)", filename):
            raise ValueError("Unexpected report photo name")
        return self.image_embedder.embed([self.uploads / filename])[0]

    def images(self, report):
        vectors = []
        for name in report.photos:
            try:
                vectors.append(self.photo_vector(name))
            except (OSError, ValueError):
                continue
        return vectors

    def rank(self, comparison):
        source = comparison.source
        source_text = self.text_vector(source.description)
        source_name = self.text_vector(source.title)
        source_photos = self.images(source)
        results = []
        image_pairs = 0
        visual_suggestions = 0
        for other in comparison.candidates:
            description = float(source_text @ self.text_vector(other.description))
            title = float(source_name @ self.text_vector(other.title))
            semantic = 0.85 * description + 0.15 * title
            other_photos = self.images(other) if source_photos else []
            reason = "description"
            visual = None
            if other_photos:
                image_pairs += 1
                cosine = max(float(a @ b) for a in source_photos for b in other_photos)
                visual = float(np.clip((cosine - 0.55) / 0.40, 0.0, 1.0))
                reason = "description_image"
            if semantic < self.minimum and (visual is None or visual < self.minimum_visual):
                continue
            score = semantic
            if source.location and source.location.casefold() == other.location.casefold():
                score += 0.02 * (1.0 - score)
            if visual is not None:
                score = 0.65 * score + 0.35 * visual
                visual_suggestions += 1
            results.append(dict(id=other.id, score=round(float(np.clip(score, 0, 1)) * 100, 2), reason=reason))
        self.last_image_pairs = image_pairs
        self.last_visual_suggestions = visual_suggestions
        return sorted(results, key=lambda x: x["score"], reverse=True)
