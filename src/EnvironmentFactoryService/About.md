# EnvironmentFactoryService — About

**Stack:** Python 3 + FastAPI (shells out to Blender)
**Role:** Procedural Blender environment template generator.
**Status:** fleshed-out — **A.6 / KAN-6**.

## What's in this folder
- `app.py` — FastAPI
- `Dockerfile`, `requirements.txt`
- `blender_scripts/` — env-construction scripts
- `specs/` — environment spec registry

## Entry point
- `GET /healthz`
- `GET /env/specs` — list available environments
- `POST /env/build` — generate a `template.blend`

Output: `/app/media/environments/{envId}/template.blend` + thumbnail.

## Role in the pipeline
Builds the "stage" (camera + sun light + world HDRI slot + basic geometry) into which characters/assets land. Pairs with **RiggingService** and **BlenderWorker**.

## Notable
- `BLENDER_BIN` config (default `/usr/bin/blender`).
- Subprocess pattern mirrors DepthService / RiggingService.

## Honest verdict
Real procedural generation via real Blender. Spec-registry-driven.
