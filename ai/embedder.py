"""Image embeddings for the Foundit visual matcher."""
from __future__ import annotations

import gc
from io import BytesIO
from pathlib import Path
from typing import TypeAlias

import numpy as np
from PIL import Image, ImageOps
from sentence_transformers import SentenceTransformer

ImageInput: TypeAlias = str | Path | bytes | Image.Image


class ImageEmbedder:
    """Small CLIP image encoder matching the interface used by matcher.py."""

    def __init__(self, model_name: str):
        # The short alias resolves to the sentence-transformers model requested in the project brief.
        model_id = (
            "sentence-transformers/clip-ViT-B-32"
            if model_name in {"clip-ViT-B-32", "clip-ViT-B-32/"}
            else model_name
        )
        self.model = SentenceTransformer(model_id, device=None)
        # Foundit's visual matcher only embeds images. SentenceTransformers' CLIP
        # checkpoint also loads a text tower, which is unused here and consumes
        # enough RAM to crowd out the multilingual report ranker on small hosts.
        clip = next((
            module for module in self.model.modules()
            if hasattr(module, "vision_model")
            and hasattr(module, "text_model")
            and hasattr(module, "text_projection")
        ), None)
        if clip is not None:
            clip.text_model = None
            clip.text_projection = None
            gc.collect()
        dimension = self.model.get_sentence_embedding_dimension()
        if dimension is None:
            # The CLIP-only SentenceTransformer module has no text sentence dimension.
            # Infer the image-vector width with a one-time neutral probe instead.
            probe = self.model.encode(
                [Image.new("RGB", (224, 224), color="white")],
                convert_to_numpy=True,
                normalize_embeddings=True,
                show_progress_bar=False,
            )
            dimension = np.asarray(probe).shape[-1]
        self.dim = int(dimension)

    @staticmethod
    def _open(image: ImageInput) -> Image.Image:
        if isinstance(image, Image.Image):
            source = image.copy()
        elif isinstance(image, bytes):
            source = Image.open(BytesIO(image))
        else:
            source = Image.open(str(image))
        source = ImageOps.exif_transpose(source)
        return source.convert("RGB")

    def embed(self, images: list[ImageInput], tta: bool = False) -> np.ndarray:
        if not images:
            return np.empty((0, self.dim), dtype=np.float32)

        prepared = [self._open(image) for image in images]
        if not tta:
            vectors = self.model.encode(
                prepared,
                convert_to_numpy=True,
                normalize_embeddings=True,
                show_progress_bar=False,
            )
            return np.asarray(vectors, dtype=np.float32)

        # Average the original and mirrored views for less orientation-sensitive queries.
        augmented = [view for image in prepared for view in (image, ImageOps.mirror(image))]
        encoded = self.model.encode(
            augmented,
            convert_to_numpy=True,
            normalize_embeddings=True,
            show_progress_bar=False,
        )
        encoded = np.asarray(encoded, dtype=np.float32).reshape(len(prepared), 2, self.dim)
        averaged = encoded.mean(axis=1, dtype=np.float32)
        norms = np.linalg.norm(averaged, axis=1, keepdims=True)
        return np.divide(averaged, np.maximum(norms, 1e-12), dtype=np.float32)
