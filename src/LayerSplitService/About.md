# LayerSplitService — About

**Stack:** Python 3 + FastAPI
**Role:** Depth-based parallax layer splitter with LaMa inpainting for revealed gaps.
**Status:** fleshed-out — **A.4 / KAN-7 (real)**.

## What's in this folder
- `app.py` — FastAPI
- `Dockerfile`, `requirements.txt`

## Entry point
- `POST /split` — multipart: `image`, `depth`, `numLayers=3` → multipart of N layers

## How it works
1. Takes matte painting + depth map (from **DepthService**).
2. Equal-population bucketing across depth → N layer masks.
3. **LaMa inpainting** fills the gaps revealed behind each layer.
4. Returns clean per-layer PNGs ready for ParallaxComposer.

## Roadmap (honest)
- Phase X (now): depth-based bucketing.
- Phase Y (next): SAM2 + GroundingDINO for semantic layer splits.

## Role in the pipeline
**DepthService** → **LayerSplitService** → **ParallaxComposer**.

## Honest verdict
Real LaMa inpainting, real depth bucketing. Semantic version is honest-deferred.
