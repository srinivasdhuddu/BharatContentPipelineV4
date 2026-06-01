# LipSyncAnimatorService — About

**Stack:** Python 3 + FastAPI + CUDA
**Role:** Talking-head animator wrapper (Wav2Lip / SadTalker / Hallo, env-selectable).
**Status:** fleshed-out — **M.1b.4 / KAN-20**.

## What's in this folder
- `app.py` — FastAPI
- `Dockerfile`, `requirements.txt`

## Entry point
- `GET /healthz`
- `POST /animate` — keyframe image + voice WAV → MP4

Backend selected by `LIPSYNC_BACKEND` env (default **Wav2Lip**). Checkpoint at `${LIPSYNC_MODELS_PATH}/wav2lip/wav2lip_gan.pth`.

## Role in the pipeline
Body field names match the **FirstMovieRenderer** (KAN-17) contract used by OrchestratorService. Lazy model loading on first call.

## Honest dependencies
- Wav2Lip checkpoint file (must be downloaded separately).
- NVIDIA Container Toolkit for CUDA in Docker.

## Honest verdict
Real ffmpeg + real model inference. No synthetic output. Drift verification lives in `LipSyncController` (C# side) — not here.
