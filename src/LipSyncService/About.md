# LipSyncService — About

**Stack:** Python 3 + FastAPI
**Role:** Multi-modal lip-sync orchestration (visemes, 2D, 3D rigged, drift detection).
**Status:** fleshed-out — **A.7 / KAN-13**.

## What's in this folder
- `app.py` — FastAPI
- `download_models.py` — model checkpoint fetcher
- `drift_detector.py` — real audio-visual correlation (`compute_av_drift_ms`)
- `Dockerfile`, `requirements.txt`
- `scripts/`

## Endpoints
- `GET /healthz`
- `POST /lipsync/visemes` — Rhubarb-based viseme extraction
- `POST /lipsync/2d` — LivePortrait / SadTalker 2D animation
- `POST /lipsync/3d` — rigged blend animation
- `POST /lipsync/drift-check` — A/V drift measurement (ms)

All paths are container paths (`/app/media/...`). Eye blink + head motion are optional toggles.

## Role in the pipeline
Companion to **LipSyncAnimatorService**. Where Animator does the visual frames, this service governs the **timing correctness** (visemes + drift).

## Honest verdict
`drift_detector.py` is real correlation code, not a placeholder. Three real lip-sync pipelines wired.
