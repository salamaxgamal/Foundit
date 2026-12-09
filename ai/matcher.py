"""الواجهة الرئيسية: إضافة أغراض + البحث بنسبة تطابق."""
from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path

import numpy as np

from embedder import ImageEmbedder, ImageInput
from vector_store import VectorStore


@dataclass
class Match:
    item_id: str
    percent: float      # نسبة التطابق 0-100
    cosine: float       # القيمة الخام
    best_image: str     # أقرب صورة للغرض


class ImageMatcher:
    def __init__(self, low: float = 0.55, high: float = 0.95, model_name: str = "clip-ViT-B-32"):
        # low: تشابه أقل منه = 0%   |  high: تشابه أعلى منه = 100%
        if not 0 <= low < high <= 1:
            raise ValueError("لازم 0 <= low < high <= 1")
        self.embedder = ImageEmbedder(model_name)
        self.store = VectorStore(self.embedder.dim)
        self.low, self.high = low, high

    def _to_percent(self, cos: float) -> float:
        pct = (cos - self.low) / (self.high - self.low) * 100
        return round(float(np.clip(pct, 0, 100)), 1)

    # ---- إدارة الأغراض ----
    def add_item(self, item_id: str | int, images: list[ImageInput], refs: list[str] | None = None) -> None:
        if not images:
            raise ValueError("لازم صورة واحدة على الأقل")
        refs = refs or [f"{item_id}#{i}" for i in range(len(images))]
        self.store.add(str(item_id), self.embedder.embed(images), refs)

    def remove_item(self, item_id: str | int) -> int:
        return self.store.remove(str(item_id))

    def save(self, path: str | Path) -> None:
        self.store.save(path)

    def load(self, path: str | Path) -> None:
        self.store.load(path)
        if self.store.index.d != self.embedder.dim:
            raise ValueError(
                f"حجم الـ store ({self.store.index.d}) مش مطابق للموديل ({self.embedder.dim}). "
                "غالبًا الفهرس اتبنى بموديل تاني."
            )

    # ---- البحث ----
    def search(self, image: ImageInput, top_k: int = 5, min_percent: float = 40.0) -> list[Match]:
        if len(self.store) == 0:
            return []
        try:
            query = self.embedder.embed([image], tta=True)[0]
        except Exception as e:
            raise ValueError(f"تعذّر قراءة الصورة: {e}") from e

        matches = [
            Match(item, self._to_percent(cos), round(cos, 4), ref)
            for item, cos, ref in self.store.search(query, k=top_k)
        ]
        # search بترجّع النتايج مترتبة بالفعل، فبنفلتر بس
        return [m for m in matches if m.percent >= min_percent]