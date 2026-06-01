# BlenderWorker — About

**Stack:** Python 3 (RabbitMQ consumer; CUDA-capable)
**Role:** Headless Blender executor. Listens on the bus, renders, publishes outcome events.
**Status:** fleshed-out — **BL.3 / BL.4 / BL.6 REAL** (X4 closed the stub gap).

## What's in this folder
- `worker.py` — RabbitMQ consumer (main entrypoint)
- `renderer.py` — `blender -b -P` invocation + diagnostic FFmpeg fallback
- `http_app.py` — optional HTTP face
- `entrypoint.sh`, `Dockerfile`, `requirements.txt`
- `blender_scripts/` — the actual `.py` scripts shipped into Blender

## Entry point
`worker.py` connects to RabbitMQ → consumes `BlenderJobRequested` → invokes `renderer.py` → publishes `BlenderJobCompletedEvent` or `BlenderJobFailedEvent`.

## Role in the pipeline
The render execution unit. CinematicRenderService (`IBlenderJobService`) submits jobs; this worker turns them into MP4s. Production image is `linuxserver/blender:4.2`.

## Notable
- **Deterministic envelope** — identical event shape whether the render came from real Blender or the diagnostic FFmpeg fallback (used in CI without GPU).
- Hidden complexity: subprocess + headless Blender orchestration.

## Honest verdict
Real Blender path is wired and runs. Fallback exists for CI honesty (clearly labelled, not pretending). Not a stub.
