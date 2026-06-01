# ParallaxComposer — About

**Stack:** Node.js + Express + Three.js + headless-gl + FFmpeg
**Role:** Real 2.5D multi-plane parallax renderer.
**Status:** fleshed-out — **A.4 / KAN-7 (real)**.

## What's in this folder
- `server.js` — Express server
- `package.json`, `Dockerfile`

## Entry point
Express (env-configurable port, default `:8080`):
- `GET /healthz`
- `POST /compose` — `{ width, height, fps, durationSec, camera, layers[] }`

## How it works
1. Each input layer becomes a textured plane in 3D space.
2. Camera moves (`pushIn`, `panLeft`, `panRight`, `dollyZoom`) drive planes at different rates → parallax.
3. Frames read via `gl.readPixels`.
4. Encoded as PPM → piped to FFmpeg → **H.264 MP4, yuv420p, 24 fps**.

JSON body limit: 256 MB.

## Role in the pipeline
**DepthService** → **LayerSplitService** → **ParallaxComposer** → final MP4.

## Honest verdict
Real WebGL framebuffer rendering through headless-gl. Real ffmpeg encoding. Not a placeholder.
