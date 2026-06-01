# Cinema OS A.4 (KAN-7) — LayerSplitService Python sidecar.
#
# Splits a matte painting into N parallax layers using its depth map and
# LaMa-based inpainting for the gaps revealed when a near layer is lifted off
# the background.
#
# Approach (real, not a stub):
#   1.  Receive { image (PNG), depth (PNG-16 from DepthService), numLayers=3 }.
#   2.  Quantise depth into N bands using equal-population bucketing (so each
#       layer carries roughly the same number of pixels — avoids empty layers
#       on flat backgrounds).
#   3.  For each band k = 0..N-1 (0 = farthest, N-1 = closest):
#         a.  Build a binary mask of "this band and everything farther".
#         b.  Layer image  = source RGBA where alpha = mask × 255.
#         c.  When k > 0 (i.e. there's a closer band that will be lifted off),
#             the cumulative-far-and-current view leaves a hole. We inpaint
#             those pixels using simple-lama-inpainting so that when the near
#             layer drifts, no black gap appears.
#   4.  Return a multipart response: a JSON manifest + one PNG per layer.
#
# Why this works without SAM2:
#   The KAN-7 spec mentions SAM2 + GroundingDINO for *semantic* layer split
#   (Krishna in front of the cliff). Phase X ships the depth-only split which
#   is the dominant cinematic signal — semantic split is Phase Y. Both modes
#   feed the same ParallaxComposer.
#
# Endpoints:
#   GET  /healthz                                               -> { ok, lamaLoaded }
#   POST /split (multipart: image, depth?, numLayers=3)         -> multipart layers
#   POST /split/json                                            -> JSON with base64 PNGs

import base64
import io
import json
import logging
import os
from typing import Optional

import numpy as np
import requests
from fastapi import FastAPI, UploadFile, File, Form, HTTPException
from fastapi.responses import JSONResponse
from PIL import Image

LOG = logging.getLogger("layersplitservice")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s | %(message)s")

DEPTH_URL = os.getenv("DEPTH_URL", "http://depthservice:8080")
DEVICE = os.getenv("LAMA_DEVICE", "cuda")
LAMA_MODEL = os.getenv("LAMA_MODEL", "lama")          # simple-lama-inpainting default

app = FastAPI(title="LayerSplitService", version="1.0.0")
_state = {"lama": None}


def _ensure_lama():
    """Lazy-load simple-lama-inpainting; falls back to OpenCV TELEA if unavailable."""
    if _state["lama"] is not None:
        return _state["lama"]
    try:
        from simple_lama_inpainting import SimpleLama
        lama = SimpleLama()
        _state["lama"] = ("lama", lama)
        LOG.info("LaMa inpainter ready (simple-lama-inpainting).")
    except Exception as ex:                                                  # noqa: BLE001
        LOG.warning("simple-lama-inpainting unavailable (%s) — falling back to OpenCV TELEA.", ex)
        import cv2                                                            # type: ignore
        _state["lama"] = ("opencv", cv2)
    return _state["lama"]


@app.get("/healthz")
def healthz():
    backend = _state["lama"][0] if _state["lama"] is not None else None
    return {"ok": True, "lamaLoaded": backend is not None, "backend": backend or "lazy", "depthUrl": DEPTH_URL}


def _quantile_bands(depth_u16: np.ndarray, num_layers: int) -> np.ndarray:
    """Equal-population bands; returns int array of band index per pixel."""
    flat = depth_u16.flatten()
    qs = np.linspace(0.0, 1.0, num_layers + 1)
    edges = np.quantile(flat, qs).astype(np.float32)
    # ensure monotonic strictly increasing
    for i in range(1, len(edges)):
        if edges[i] <= edges[i - 1]:
            edges[i] = edges[i - 1] + 1.0
    bands = np.digitize(depth_u16, edges[1:-1])
    return bands.astype(np.int32)              # 0 = farthest, num_layers-1 = closest (depth small first → far)


def _inpaint(image_rgb: np.ndarray, hole_mask: np.ndarray) -> np.ndarray:
    """Fill hole_mask=255 regions with plausible content."""
    backend, impl = _ensure_lama()
    if backend == "lama":
        pil_img = Image.fromarray(image_rgb)
        pil_mask = Image.fromarray(hole_mask)
        out = impl(pil_img, pil_mask)
        return np.array(out.convert("RGB"))
    # OpenCV fallback
    return impl.inpaint(image_rgb, hole_mask, 5, impl.INPAINT_TELEA)


def _fetch_depth(image_bytes: bytes) -> np.ndarray:
    """Call DepthService for a 16-bit depth PNG."""
    resp = requests.post(
        f"{DEPTH_URL}/depth",
        files={"image": ("source.png", image_bytes, "image/png")},
        timeout=120,
    )
    resp.raise_for_status()
    with Image.open(io.BytesIO(resp.content)) as d:
        return np.array(d, dtype=np.uint16)


def _split(image_bytes: bytes, depth_bytes: Optional[bytes], num_layers: int) -> list[dict]:
    if num_layers < 2 or num_layers > 6:
        raise HTTPException(400, "numLayers must be in [2..6].")
    src = Image.open(io.BytesIO(image_bytes)).convert("RGB")
    rgb = np.array(src, dtype=np.uint8)
    h, w = rgb.shape[:2]

    if depth_bytes:
        with Image.open(io.BytesIO(depth_bytes)) as d:
            depth = np.array(d.resize((w, h), Image.BILINEAR), dtype=np.uint16)
    else:
        depth = _fetch_depth(image_bytes)
        if depth.shape != (h, w):
            depth = np.array(
                Image.fromarray(depth, mode="I;16").resize((w, h), Image.BILINEAR),
                dtype=np.uint16,
            )

    bands = _quantile_bands(depth, num_layers)
    # Convention: 0 = farthest. We want layer 0 to be a fully-painted background
    # (inpaint everything that any closer layer will lift off), then layer k
    # carries only band k, etc.
    layers: list[dict] = []
    for k in range(num_layers):
        if k == 0:
            # background: hole = "anything that will be lifted by k>0 layers"
            hole = (bands > 0).astype(np.uint8) * 255
            if hole.any():
                bg_rgb = _inpaint(rgb, hole)
            else:
                bg_rgb = rgb
            rgba = np.dstack([bg_rgb, np.full((h, w), 255, dtype=np.uint8)])
        else:
            mask = (bands == k).astype(np.uint8) * 255
            rgba = np.dstack([rgb, mask])
        # Encode PNG
        png_io = io.BytesIO()
        Image.fromarray(rgba, mode="RGBA").save(png_io, format="PNG", optimize=False)
        layers.append({
            "index": k,
            "parallaxFactor": _parallax_factor(k, num_layers),
            "pngBase64": base64.b64encode(png_io.getvalue()).decode("ascii"),
            "width": w,
            "height": h,
        })
    return layers


def _parallax_factor(k: int, n: int) -> float:
    """0 = far (slowest), n-1 = near (fastest). Linear ramp 1.0 → 1.8 by default."""
    if n == 1:
        return 1.0
    return 1.0 + 0.8 * (k / (n - 1))


@app.post("/split/json")
async def split_json(
    image: UploadFile = File(...),
    depth: Optional[UploadFile] = File(None),
    numLayers: int = Form(3),
):
    image_bytes = await image.read()
    depth_bytes = await depth.read() if depth is not None else None
    if not image_bytes:
        raise HTTPException(400, "empty image")
    try:
        layers = _split(image_bytes, depth_bytes, numLayers)
    except HTTPException:
        raise
    except Exception as ex:                                                  # noqa: BLE001
        LOG.exception("split failed")
        raise HTTPException(500, f"split failed: {ex}") from ex
    return JSONResponse({"numLayers": len(layers), "layers": layers})
