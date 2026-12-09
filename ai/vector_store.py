"""تخزين الـ embeddings والبحث باستخدام FAISS (cosine similarity)."""
from __future__ import annotations

import json
from pathlib import Path

import faiss
import numpy as np



def _p(path: Path, suffix: str) -> Path:
    # append, don't replace, so names containing dots are safe
    return Path(str(path) + suffix)

class VectorStore:
    def __init__(self, dim: int):
        self.dim = dim
        # IndexFlatIP = inner product، ومع vectors متطبّعة يساوي cosine
        self.index = faiss.IndexFlatIP(dim)
        self.item_ids: list[str] = []
        self.image_refs: list[str] = []

    def __len__(self) -> int:
        return len(self.item_ids)

    @staticmethod
    def _prep(vectors: np.ndarray) -> np.ndarray:
        v = np.ascontiguousarray(vectors, dtype=np.float32)
        if v.ndim == 1:
            v = v.reshape(1, -1)
        faiss.normalize_L2(v)  # تطبيع عشان inner product = cosine
        return v

    def add(self, item_id: str, vectors: np.ndarray, refs: list[str]) -> None:
        v = self._prep(vectors)
        if len(refs) != len(v):
            raise ValueError("عدد refs لازم يساوي عدد الصور")
        self.index.add(v)
        self.item_ids += [str(item_id)] * len(v)
        self.image_refs += refs

    def remove(self, item_id: str) -> int:
        """FAISS Flat مش بيدعم الحذف بسهولة، فبنعيد بناء الفهرس."""
        keep = [i for i, x in enumerate(self.item_ids) if x != str(item_id)]
        removed = len(self.item_ids) - len(keep)
        if removed == 0:
            return 0
        if keep:
            old = self.index.reconstruct_n(0, self.index.ntotal)
            kept = old[keep]
        else:
            kept = np.empty((0, self.dim), dtype=np.float32)
        self.index = faiss.IndexFlatIP(self.dim)
        if len(kept):
            self.index.add(kept)
        self.item_ids = [self.item_ids[i] for i in keep]
        self.image_refs = [self.image_refs[i] for i in keep]
        return removed

    def search(self, query: np.ndarray, k: int = 5) -> list[tuple[str, float, str]]:
        """يرجّع أعلى k أغراض مختلفة: [(item_id, cosine, image_ref)]."""
        if len(self) == 0:
            return []
        q = self._prep(query)
        # نجيب أكتر من k لأن الغرض الواحد ممكن له أكتر من صورة
        fetch = min(len(self), max(k * 5, 50))
        sims, idxs = self.index.search(q, fetch)

        best: dict[str, tuple[float, int]] = {}
        for sim, idx in zip(sims[0], idxs[0]):
            if idx == -1:
                continue
            item = self.item_ids[idx]
            if item not in best:  # النتائج مترتبة، فأول ظهور هو الأفضل
                best[item] = (float(sim), int(idx))
            if len(best) == k:
                break
        return [(item, s, self.image_refs[i]) for item, (s, i) in best.items()]

    def save(self, path: str | Path) -> None:
        path = Path(path)
        path.parent.mkdir(parents=True, exist_ok=True)
        faiss.write_index(self.index, str(_p(path, ".faiss")))
        _p(path, ".json").write_text(
            json.dumps({"item_ids": self.item_ids, "image_refs": self.image_refs}, ensure_ascii=False),
            encoding="utf-8",
        )

    def load(self, path: str | Path) -> None:
        path = Path(path)
        self.index = faiss.read_index(str(_p(path, ".faiss")))
        meta = json.loads(_p(path, ".json").read_text(encoding="utf-8"))
        self.item_ids, self.image_refs = meta["item_ids"], meta["image_refs"]