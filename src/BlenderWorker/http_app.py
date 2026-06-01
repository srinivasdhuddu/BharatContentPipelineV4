# KAN-34 — Cinematic3D HTTP sidecar for BlenderWorker.
#
# Why this exists:
#   The orchestrator's Cinematic3D dispatcher hands {env.blend, char.blend[],
#   camera, lights, duration} to the renderer. The legacy CinematicRenderService
#   is ffmpeg-only and physically cannot consume .blend files. This sidecar
#   exposes a synchronous HTTP entrypoint that drives Blender headlessly via
#   blender_scripts/compose_cinematic_scene.py and writes a real 3D MP4.
#
# Surface:
#   GET  /health               -> 200 {"status":"ok","blender":<bool>}
#   POST /render/cinematic     -> 200 {success, outputMp4Path, durationSec, costUsd}
#                              -> 4xx on bad request, 5xx on render failure
#
# This sidecar runs INSIDE the same container as worker.py. Both are launched
# by the entrypoint so a single bharat_blender container hosts both the
# RabbitMQ consumer (legacy procedural scene/char jobs) and this new HTTP
# composer (KAN-34 cinematic scene jobs).

from __future__ import annotations

import json
import logging
import os
import subprocess
import time
import uuid
from pathlib import Path

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

log = logging.getLogger("blender-http")

BLENDER_BIN          = os.getenv("BLENDER_BIN", "blender")
BLENDER_TIMEOUT_SEC  = int(os.getenv("BLENDER_HTTP_TIMEOUT_SEC", str(30 * 60)))
BLENDER_COST_PER_SEC = float(os.getenv("BLENDER_COST_PER_SEC", "0.00139"))
COMPOSE_SCRIPT       = Path(__file__).resolve().parent / "blender_scripts" / "compose_cinematic_scene.py"
# Tier-C · Phase C3 — EEVEE-Next entrypoint, driven via xvfb-run.
EEVEE_XVFB_SCRIPT    = Path(__file__).resolve().parent / "blender_scripts" / "render_eevee_xvfb.py"
XVFB_RUN_BIN         = os.getenv("XVFB_RUN_BIN", "xvfb-run")
DEFAULT_OUTPUT_ROOT  = os.getenv("BLENDER_OUTPUT_ROOT", "/app/media/blender")


class CinematicRenderRequest(BaseModel):
    sourceJobId: str = Field(..., description="Caller's correlation id (beat / shot id).")
    envBlendPath: str = Field(..., description="Absolute path to env .blend inside the container.")
    characterBlendPaths: list[str] = Field(default_factory=list)
    outputMp4Path: str = Field(..., description="Absolute target mp4 path inside the container.")
    durationSec: float = Field(6.0, gt=0, le=300)
    fps: int = Field(24, ge=12, le=60)
    widthPx: int = Field(1920, ge=320, le=4096)
    heightPx: int = Field(1080, ge=240, le=4096)
    lighting: str | None = Field(default=None, description="Lighting preset name.")
    lensMm: float = Field(50.0, gt=0, le=300)
    cameraPreset: str | None = Field(default=None, description="Camera preset name.")


class CinematicRenderResponse(BaseModel):
    success: bool
    outputMp4Path: str
    durationSec: float
    costUsd: float
    engineId: str


def _blender_available() -> bool:
    from shutil import which
    return which(BLENDER_BIN) is not None


app = FastAPI(title="BlenderWorker HTTP sidecar", version="1.0.0")


@app.get("/health")
def health() -> dict:
    return {
        "status": "ok",
        "blender": _blender_available(),
        "composeScript": COMPOSE_SCRIPT.is_file(),
    }


@app.post("/render/cinematic", response_model=CinematicRenderResponse)
def render_cinematic(req: CinematicRenderRequest) -> CinematicRenderResponse:
    if not _blender_available():
        raise HTTPException(status_code=503, detail="Blender binary not on PATH inside this container.")
    if not COMPOSE_SCRIPT.is_file():
        raise HTTPException(status_code=500, detail=f"Compose script missing at {COMPOSE_SCRIPT}.")

    # Validate input paths up-front for clearer errors than Blender's stack trace.
    if not Path(req.envBlendPath).is_file():
        raise HTTPException(status_code=400, detail=f"envBlendPath not found: {req.envBlendPath}")
    missing = [p for p in req.characterBlendPaths if not Path(p).is_file()]
    if missing:
        raise HTTPException(status_code=400, detail=f"characterBlendPaths missing: {missing}")

    Path(req.outputMp4Path).parent.mkdir(parents=True, exist_ok=True)

    # Write spec sidecar in the output directory so it survives for diagnostics
    # if Blender crashes mid-render (we can replay it manually).
    spec_path = Path(req.outputMp4Path).with_suffix(".compose.json")
    spec = {
        "envBlendPath":        req.envBlendPath,
        "characterBlendPaths": req.characterBlendPaths,
        "outputMp4Path":       req.outputMp4Path,
        "durationSec":         req.durationSec,
        "fps":                 req.fps,
        "widthPx":             req.widthPx,
        "heightPx":            req.heightPx,
        "lighting":            req.lighting or "default",
        "lensMm":              req.lensMm,
        "cameraPreset":        req.cameraPreset or "default",
    }
    spec_path.write_text(json.dumps(spec, separators=(",", ":")), encoding="utf-8")

    cmd = [
        BLENDER_BIN, "-b",
        "--factory-startup",
        "--python-exit-code", "1",
        "-P", str(COMPOSE_SCRIPT),
        "--", str(spec_path),
    ]
    log.info("[%s] Spawning Blender: %s", req.sourceJobId, " ".join(cmd))
    started = time.perf_counter()
    try:
        proc = subprocess.run(  # noqa: S603 — args fully controlled
            cmd,
            capture_output=True,
            text=True,
            timeout=BLENDER_TIMEOUT_SEC,
            check=False,
        )
    except subprocess.TimeoutExpired as ex:
        elapsed = time.perf_counter() - started
        log.error("[%s] Blender timed out after %.1fs", req.sourceJobId, elapsed)
        raise HTTPException(status_code=504, detail=f"Blender timed out after {elapsed:.0f}s") from ex

    elapsed = time.perf_counter() - started

    if proc.returncode != 0:
        tail_out = (proc.stdout or "")[-2000:]
        tail_err = (proc.stderr or "")[-2000:]
        log.error("[%s] Blender exited %s after %.1fs.\nSTDOUT:\n%s\nSTDERR:\n%s",
                  req.sourceJobId, proc.returncode, elapsed, tail_out, tail_err)
        raise HTTPException(
            status_code=500,
            detail=f"Blender exited {proc.returncode}. stderr tail: {tail_err[-500:]}",
        )

    out = Path(req.outputMp4Path)
    # Defensive: Blender's FFMPEG animation render sometimes appends a
    # '<startframe>-<endframe>.mp4' suffix to the filepath even with
    # use_file_extension=False. If the requested file isn't there, look for
    # any sibling '<stem>*.mp4' that was just produced and rename it.
    if not out.is_file():
        siblings = sorted(
            out.parent.glob(f"{out.stem}*.mp4"),
            key=lambda p: p.stat().st_mtime,
            reverse=True,
        )
        candidate = next((p for p in siblings if p != out and p.stat().st_size > 1024), None)
        if candidate is not None:
            log.info("[%s] Renaming Blender output %s -> %s", req.sourceJobId, candidate, out)
            try:
                candidate.replace(out)
            except Exception as ex:
                log.error("[%s] Rename failed: %s", req.sourceJobId, ex)

    if not out.is_file() or out.stat().st_size == 0:
        raise HTTPException(
            status_code=500,
            detail=f"Blender exited 0 but produced no mp4 at {req.outputMp4Path}",
        )

    cost = round(elapsed * BLENDER_COST_PER_SEC, 4)
    log.info("[%s] Render OK: %s (%.1fs, $%.4f)", req.sourceJobId, out, elapsed, cost)

    # Best-effort: keep the spec sidecar around for forensic replay; do not delete.

    return CinematicRenderResponse(
        success=True,
        outputMp4Path=str(out),
        durationSec=elapsed,
        costUsd=cost,
        engineId="blender-cinematic-compose-v1",
    )


# ─── Tier-C · Phase C3 — EEVEE-Next-via-xvfb endpoint ──────────────────────
#
# Reason-trace namespace: tierc.eevee.worker.<axis>
#
# Hard rules (charter rule #12):
#   * Refuses to start if $DISPLAY is set on the worker process (the
#     wrapped child gets DISPLAY from xvfb-run only). Anti-EGL guard.
#   * Refuses if `xvfb-run` is not on PATH.
#   * Refuses if the EEVEE entrypoint script is missing.
#   * Validates HDRI + character paths before spawning Blender.
#   * No engine fallback. The Python script will exit 2 if Blender refuses
#     BLENDER_EEVEE_NEXT.

class EeveeXvfbRenderRequest(BaseModel):
    sourceJobId: str = Field(..., description="Caller's correlation id (beat / shot id).")
    characterBlendPaths: list[str] = Field(default_factory=list)
    hdriEnvPath: str = Field(..., description="Absolute path to staged HDRI (.hdr/.exr).")
    outputMp4Path: str = Field(..., description="Absolute target mp4 path inside the container.")
    durationSec: float = Field(6.0, gt=0, le=300)
    fps: int = Field(24, ge=12, le=60)
    widthPx: int = Field(1920, ge=320, le=4096)
    heightPx: int = Field(1080, ge=240, le=4096)
    lighting: str | None = Field(default=None)
    lensMm: float = Field(50.0, gt=0, le=300)
    cameraPreset: str | None = Field(default=None)
    engine: str = Field("BLENDER_EEVEE_NEXT", description="Must be BLENDER_EEVEE_NEXT.")


class EeveeXvfbRenderResponse(BaseModel):
    success: bool
    outputMp4Path: str
    durationSec: float
    costUsd: float
    engineId: str


def _xvfb_available() -> bool:
    from shutil import which
    return which(XVFB_RUN_BIN) is not None


@app.get("/eevee-xvfb/health")
def eevee_xvfb_health() -> dict:
    return {
        "status": "ok",
        "blender": _blender_available(),
        "xvfbRun": _xvfb_available(),
        "entrypoint": EEVEE_XVFB_SCRIPT.is_file(),
        "displaySet": bool(os.environ.get("DISPLAY", "")),
    }


@app.post("/render/eevee-xvfb", response_model=EeveeXvfbRenderResponse)
def render_eevee_xvfb(req: EeveeXvfbRenderRequest) -> EeveeXvfbRenderResponse:
    if req.engine != "BLENDER_EEVEE_NEXT":
        raise HTTPException(
            status_code=400,
            detail=f"[tierc.eevee.worker.engine] engine must be BLENDER_EEVEE_NEXT; got {req.engine!r}",
        )
    if os.environ.get("DISPLAY", ""):
        # Real DISPLAY leaked into the worker process → refuse before spawning.
        raise HTTPException(
            status_code=503,
            detail="[tierc.eevee.worker.display] $DISPLAY is set on the worker; "
                   "refusing to spawn Blender to avoid EGL contamination.",
        )
    if not _blender_available():
        raise HTTPException(
            status_code=503,
            detail="[tierc.eevee.worker.blender] Blender binary not on PATH inside this container.",
        )
    if not _xvfb_available():
        raise HTTPException(
            status_code=503,
            detail=f"[tierc.eevee.worker.xvfb] {XVFB_RUN_BIN!r} not on PATH; "
                   "Tier-C requires a real virtual framebuffer (no EGL fallback).",
        )
    if not EEVEE_XVFB_SCRIPT.is_file():
        raise HTTPException(
            status_code=500,
            detail=f"[tierc.eevee.worker.script] entrypoint missing at {EEVEE_XVFB_SCRIPT}",
        )

    if not Path(req.hdriEnvPath).is_file():
        raise HTTPException(
            status_code=400,
            detail=f"[tierc.eevee.worker.hdri] hdriEnvPath not found: {req.hdriEnvPath}",
        )
    if not req.characterBlendPaths:
        raise HTTPException(
            status_code=400,
            detail="[tierc.eevee.worker.characters] characterBlendPaths is empty.",
        )
    missing = [p for p in req.characterBlendPaths if not Path(p).is_file()]
    if missing:
        raise HTTPException(
            status_code=400,
            detail=f"[tierc.eevee.worker.characters] missing: {missing}",
        )

    Path(req.outputMp4Path).parent.mkdir(parents=True, exist_ok=True)

    spec_path = Path(req.outputMp4Path).with_suffix(".eevee.json")
    spec = {
        "characterBlendPaths": req.characterBlendPaths,
        "hdriEnvPath":         req.hdriEnvPath,
        "outputMp4Path":       req.outputMp4Path,
        "durationSec":         req.durationSec,
        "fps":                 req.fps,
        "widthPx":             req.widthPx,
        "heightPx":            req.heightPx,
        "lighting":            req.lighting or "default",
        "lensMm":              req.lensMm,
        "cameraPreset":        req.cameraPreset or "default",
    }
    spec_path.write_text(json.dumps(spec, separators=(",", ":")), encoding="utf-8")

    cmd = [
        XVFB_RUN_BIN, "-a",
        BLENDER_BIN, "-b",
        "--factory-startup",
        "--python-exit-code", "1",
        "-P", str(EEVEE_XVFB_SCRIPT),
        "--", str(spec_path),
    ]
    log.info("[tierc.eevee.worker.spawn] [%s] %s", req.sourceJobId, " ".join(cmd))
    started = time.perf_counter()
    try:
        proc = subprocess.run(  # noqa: S603 — args fully controlled
            cmd,
            capture_output=True,
            text=True,
            timeout=BLENDER_TIMEOUT_SEC,
            check=False,
        )
    except subprocess.TimeoutExpired as ex:
        elapsed = time.perf_counter() - started
        raise HTTPException(
            status_code=504,
            detail=f"[tierc.eevee.worker.timeout] Blender timed out after {elapsed:.0f}s",
        ) from ex

    elapsed = time.perf_counter() - started

    if proc.returncode != 0:
        tail_err = (proc.stderr or "")[-2000:]
        log.error("[tierc.eevee.worker.exit] [%s] rc=%s elapsed=%.1fs stderr=%s",
                  req.sourceJobId, proc.returncode, elapsed, tail_err)
        raise HTTPException(
            status_code=500,
            detail=f"[tierc.eevee.worker.exit] Blender exited {proc.returncode}. "
                   f"stderr tail: {tail_err[-500:]}",
        )

    out = Path(req.outputMp4Path)
    if not out.is_file() or out.stat().st_size == 0:
        raise HTTPException(
            status_code=500,
            detail=f"[tierc.eevee.worker.output] Blender exited 0 but produced no mp4 at {req.outputMp4Path}",
        )

    cost = round(elapsed * BLENDER_COST_PER_SEC, 4)
    log.info("[tierc.eevee.worker.ok] [%s] %s (%.1fs, $%.4f)", req.sourceJobId, out, elapsed, cost)

    return EeveeXvfbRenderResponse(
        success=True,
        outputMp4Path=str(out),
        durationSec=elapsed,
        costUsd=cost,
        engineId="blender-eevee-next-xvfb-v1",
    )
