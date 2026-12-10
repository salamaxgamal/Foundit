"""Rank lost/found pairs using multilingual descriptions and optional CLIP image evidence."""
import os
import re
from functools import lru_cache
from pathlib import Path
import numpy as np
from pydantic import BaseModel, Field
from sentence_transformers import SentenceTransformer


class ReportEvidence(BaseModel):
    """Bounded text and photo metadata supplied for one report."""

    id: int
    description: str = Field(max_length=4500)
    title: str = Field(max_length=150)
    location: str = Field(max_length=255)
    photos: list[str] = Field(max_length=8)


class Comparison(BaseModel):
    """One source report and the candidate reports to compare against it."""

    source: ReportEvidence
    candidates: list[ReportEvidence] = Field(max_length=64)


class ReportRanker:
    """Rank candidate reports with multilingual text and optional CLIP signals."""

    def __init__(self, image_embedder):
        self.model_id = os.getenv("TEXT_MODEL_ID", "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2")
        self.model = SentenceTransformer(self.model_id, device="cpu", trust_remote_code=False)
        self.image_embedder = image_embedder
        self.uploads = Path(os.getenv("MATCH_UPLOADS_PATH", "/app/uploads"))
        self.minimum = float(os.getenv("TEXT_MATCH_THRESHOLD", "0.55"))
        if not 0 <= self.minimum <= 1:
            raise ValueError("TEXT_MATCH_THRESHOLD must be between 0 and 1")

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
        """Return candidates above the text threshold, ordered by final score."""
        source = comparison.source
        source_text = self.text_vector(source.description)
        source_name = self.text_vector(source.title)
        source_photos = self.images(source)
        results = []
        for other in comparison.candidates:
            description = float(source_text @ self.text_vector(other.description))
            title = float(source_name @ self.text_vector(other.title))
            # Give report descriptions more weight than item titles.
            semantic = 0.85 * description + 0.15 * title
            if semantic < self.minimum:
                continue
            score = semantic
            # A shared location provides a small bonus without dominating text.
            if source.location and source.location.casefold() == other.location.casefold():
                score += 0.02 * (1.0 - score)
            other_photos = self.images(other) if source_photos else []
            reason = "description"
            if other_photos:
                # Blend the strongest photo pair only when both reports have photos.
                cosine = max(float(a @ b) for a in source_photos for b in other_photos)
                visual = float(np.clip((cosine - 0.55) / 0.40, 0.0, 1.0))
                score = 0.8 * score + 0.2 * visual
                reason = "description_image"
            results.append(dict(id=other.id, score=round(float(np.clip(score, 0, 1)) * 100, 2), reason=reason))
        return sorted(results, key=lambda x: x["score"], reverse=True)
