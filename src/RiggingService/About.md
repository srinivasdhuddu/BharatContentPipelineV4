# RiggingService — About

**Stack:** Python 3 + FastAPI (shells out to Blender)
**Role:** Character auto-rigging, Mixamo retargeting, MP4 baking.
**Status:** fleshed-out — **A.5 / KAN-8**.

## What's in this folder
- `app.py` — FastAPI
- `entrypoint.sh`, `Dockerfile`, `requirements.txt`
- `blender_scripts/` — Blender Python scripts (auto-rig, retarget, bake)

## Endpoints
- `GET /healthz` → `{ ok, blender, addons }`
- `POST /rig/auto-rig` — `(meshPath, characterId)` → `riggedBlendPath`
- `POST /rig/retarget` — `(riggedBlendPath + Mixamo FBX)` → `animatedBlendPath`
- `POST /rig/bake-mp4` — render to H.264 (frame range controllable)

All paths are container paths (`/app/media/...`).

## Configuration
- `BLENDER_BIN` (default `/usr/bin/blender`)
- `SCRIPTS_DIR`, `RIGS_ROOT`
- `install_addons.py` for dependency setup

## Role in the pipeline
The character animation arm. Pairs with **EnvironmentFactoryService** (stage) and **BlenderWorker** (final render).

## Honest verdict
Real Blender subprocess pipeline. Real Mixamo retargeting. Not a stub.
