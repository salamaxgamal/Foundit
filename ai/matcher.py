"""Manage image embeddings and similarity searches for reported items."""
from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path

import numpy as np

from embedder import ImageEmbedder, ImageInput
from vector_store import VectorStore


@dataclass
class Match:
    """A report-level image match with its strongest matching photo."""

    item_id: str
    percent: float  # Scaled similarity score from 0 to 100.
    cosine: float  # Raw cosine similarity returned by the vector index.
    best_image: str  # Reference for the closest image in the matched report.


class ImageMatcher:
    """Coordinate CLIP embeddings, FAISS storage, and image search."""

    def __init__(self, low: float = 0.55, high: float = 0.95, model_name: str = "clip-ViT-B-32"):
        """Initialize the encoder and configure the display-score range."""
        if not 0 <= low < high <= 1:
            raise ValueError("low and high must satisfy 0 <= low < high <= 1")
        self.embedder = ImageEmbedder(model_name)
        self.store = VectorStore(self.embedder.dim)
        self.low, self.high = low, high

    def _to_percent(self, cos: float) -> float:
        """Scale cosine similarity into the user-facing percentage range."""
        pct = (cos - self.low) / (self.high - self.low) * 100
        return round(float(np.clip(pct, 0, 100)), 1)

    def add_item(self, item_id: str | int, images: list[ImageInput], refs: list[str] | None = None) -> None:
        """Embed and index every supplied image for a report."""
        if not images:
            raise ValueError("At least one image is required.")
        refs = refs or [f"{item_id}#{i}" for i in range(len(images))]
        self.store.add(str(item_id), self.embedder.embed(images), refs)

    def remove_item(self, item_id: str | int) -> int:
        """Remove all indexed images for a report and return the count."""
        return self.store.remove(str(item_id))

    def save(self, path: str | Path) -> None:
        """Persist the FAISS index and its report/image metadata."""
        self.store.save(path)

    def load(self, path: str | Path) -> None:
        """Restore a persisted index and verify its embedding dimensions."""
        self.store.load(path)
        if self.store.index.d != self.embedder.dim:
            raise ValueError(
                f"Index dimension ({self.store.index.d}) does not match the model "
                f"dimension ({self.embedder.dim}); the index may use a different model."
            )

    def search(self, image: ImageInput, top_k: int = 5, min_percent: float = 40.0) -> list[Match]:
        """Return the highest-ranked reports that meet the score threshold."""
        if len(self.store) == 0:
            return []
        try:
            query = self.embedder.embed([image], tta=True)[0]
        except Exception as e:
            raise ValueError(f"Could not process the query image: {e}") from e

        matches = [
            Match(item, self._to_percent(cos), round(cos, 4), ref)
            for item, cos, ref in self.store.search(query, k=top_k)
        ]
        # VectorStore returns descending scores, so filtering preserves its ranking.
        return [m for m in matches if m.percent >= min_percent]
