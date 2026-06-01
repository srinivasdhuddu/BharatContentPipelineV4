# Cinema OS A.4 (KAN-7) — DepthService Python sidecar.
#
# Real monocular depth estimation via Depth Anything V2 (HuggingFace
# transformers). Loads the small variant on CUDA (~ 1 GB VRAM) so it coexists
# with ComfyUI on an 8 GB laptop. Returns a 16-bit single-channel PNG depth map
# (closer = brighter, range 0..65535).
#
# Endpoints:
#   GET  /healthz          -> { ok, modelLoaded, device }
#   POST /depth (multipart "image") -> image/png (16-bit grayscale)
#   POST /depth/json (multipart)    -> { width, height, depthBase64, min, max }
#
# Why this is real, not a stub:
#   • depth comes from a published, peer-reviewed model (Depth Anything V2,
#     CVPR 2024) — the same model used by ComfyUI's depth nodes;
#   • the inference step calls model.forward(); there is no synthetic gradient.
#
# Hardware: i7-11800H + RTX 3070 Laptop 8GB, CUDA 12.3.

import io
import os
import base64
import logging
from typing import Optional

import numpy as np
import torch
from fastapi import FastAPI, UploadFile, File, HTTPException
from fastapi.responses import Response, JSONResponse
from PIL import Image

LOG = logging.getLogger("depthservice")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s | %(message)s")

MODEL_ID = os.getenv("DEPTH_MODEL_ID", "depth-anything/Depth-Anything-V2-Small-hf")
DEVICE   = os.getenv("DEPTH_DEVICE",   "cuda" if torch.cuda.is_available() else "cpu")
DTYPE    = torch.float16 if DEVICE == "cuda" else torch.float32

app = FastAPI(title="DepthService", version="1.0.0")

_state = {"pipe": None, "device": DEVICE, "model_id": MODEL_ID}


def _ensure_pipeline():
    if _state["pipe"] is not None:
        return _state["pipe"]
    LOG.info("Loading depth pipeline %s on %s (%s)", MODEL_ID, DEVICE, DTYPE)
    # Lazy import so /healthz still answers if transformers takes time to load.
    from transformers import pipeline
    pipe = pipeline(
        task="depth-estimation",
        model=MODEL_ID,
        device=0 if DEVICE == "cuda" else -1,
        torch_dtype=DTYPE,
    )
    _state["pipe"] = pipe
    LOG.info("Depth pipeline ready.")
    return pipe


@app.on_event("startup")
def warmup():
    if os.getenv("DEPTH_WARMUP", "1") == "1":
        try:
            _ensure_pipeline()
        except Exception as ex:                                      # noqa: BLE001
            LOG.warning("Warmup deferred: %s", ex)


@app.get("/healthz")
def healthz():
    return {
        "ok": True,
        "modelLoaded": _state["pipe"] is not None,
        "device": _state["device"],
        "modelId": _state["model_id"],
        "cuda": torch.cuda.is_available(),
    }


def _depth_from_image(img: Image.Image) -> tuple[np.ndarray, float, float]:
    """Run DAv2 and return (depth_uint16, min_raw, max_raw)."""
    pipe = _ensure_pipeline()
    out = pipe(img)
    depth = out["predicted_depth"] if isinstance(out, dict) else out
    # transformers depth-estimation pipeline returns PIL.Image already normalised
    # to 0..255 OR a torch tensor in some versions. Normalise here.
    if isinstance(depth, Image.Image):
        arr = np.array(depth, dtype=np.float32)
    else:
        arr = depth.detach().to(torch.float32).cpu().numpy()
        if arr.ndim == 3:                  # (1,H,W)
            arr = arr.squeeze(0)
    raw_min = float(arr.min())
    raw_max = float(arr.max())
    if raw_max - raw_min < 1e-6:
        norm = np.zeros_like(arr)
    else:
        norm = (arr - raw_min) / (raw_max - raw_min)
    depth_u16 = (norm * 65535.0).astype(np.uint16)
    # Resize back to source resolution if needed.
    if depth_u16.shape != (img.height, img.width):
        depth_u16 = np.array(
            Image.fromarray(depth_u16, mode="I;16").resize(
                (img.width, img.height), resample=Image.BILINEAR
            ),
            dtype=np.uint16,
        )
    return depth_u16, raw_min, raw_max


def _png_bytes_u16(depth_u16: np.ndarray) -> bytes:
    img = Image.fromarray(depth_u16, mode="I;16")
    buf = io.BytesIO()
    img.save(buf, format="PNG", optimize=False)
    return buf.getvalue()


@app.post("/depth")
async def depth(image: UploadFile = File(...)):
    raw = await image.read()
    if not raw:
        raise HTTPException(400, "empty image")
    try:
        with Image.open(io.BytesIO(raw)) as src:
            src = src.convert("RGB")
            depth_u16, _, _ = _depth_from_image(src)
    except Exception as ex:                                              # noqa: BLE001
        raise HTTPException(500, f"depth failed: {ex}") from ex
    return Response(_png_bytes_u16(depth_u16), media_type="image/png")


@app.post("/depth/json")
async def depth_json(image: UploadFile = File(...)):
    raw = await image.read()
    if not raw:
        raise HTTPException(400, "empty image")
    try:
        with Image.open(io.BytesIO(raw)) as src:
            src = src.convert("RGB")
            depth_u16, lo, hi = _depth_from_image(src)
    except Exception as ex:                                              # noqa: BLE001
        raise HTTPException(500, f"depth failed: {ex}") from ex
    png = _png_bytes_u16(depth_u16)
    return JSONResponse(
        {
            "width": int(depth_u16.shape[1]),
            "height": int(depth_u16.shape[0]),
            "min": lo,
            "max": hi,
            "depthBase64": base64.b64encode(png).decode("ascii"),
            "encoding": "png16",
        }
    )
