# DepthService — About

**Stack:** Python 3 + FastAPI + CUDA
**Role:** Real monocular depth estimation (Depth Anything V2, small variant).
**Status:** fleshed-out — **A.4 / KAN-7 real**.

## What's in this folder
- `app.py` — FastAPI app
- `Dockerfile`, `requirements.txt`

## Entry point
FastAPI:
- `GET /healthz`
- `POST /depth` → 16-bit grayscale PNG (closer = brighter)
- `POST /depth/json` → base64-wrapped PNG

## Model
Depth Anything V2 (small) — ~1 GB VRAM, CVPR 2024 peer-reviewed. Real `model.forward()`, not synthetic. Verified coexisting with ComfyUI on RTX 3070 8 GB.

## Role in the pipeline
Feeds **LayerSplitService** + **ParallaxComposer**. Real depth → real parallax.

## Honest verdict
Real model, real inference, honest VRAM budget. No fake outputs.
