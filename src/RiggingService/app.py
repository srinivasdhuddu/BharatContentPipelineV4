# Cinema OS A.5 (KAN-8) — RiggingService FastAPI app.
#
# Thin HTTP wrapper that shells out to `blender -b -P {script}` for the heavy
# work. Mirrors DepthService / IndicTtsService pattern.
#
# Endpoints:
#   GET  /healthz                                          -> { ok, blender, addons }
#   POST /rig/auto-rig                                     -> { riggedBlendPath }
#         body: { meshPath, characterId, isHumanoid=true }
#   POST /rig/retarget                                     -> { animatedBlendPath }
#         body: { riggedBlendPath, mixamoFbxPath, animationId, characterId }
#   POST /rig/bake-mp4                                     -> { mp4Path }
#         body: { animatedBlendPath, frames=[start,end], width=1920, height=1080 }
#
# All paths are container paths (typically under /app/media/...).

import os
import logging
import shlex
import subprocess
import time
import json
from pathlib import Path
from typing import List, Optional

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

LOG = logging.getLogger("riggingservice")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s | %(message)s")

BLENDER_BIN     = os.getenv("BLENDER_BIN", "/usr/bin/blender")
SCRIPTS_DIR     = Path(os.getenv("SCRIPTS_DIR", "/app/blender_scripts"))
RIGS_ROOT       = Path(os.getenv("RIGS_ROOT", "/app/media/rigs"))
ANIMATIONS_ROOT = Path(os.getenv("ANIMATIONS_ROOT", "/app/media/animations"))
MEDIA_ROOT      = Path(os.getenv("MEDIA_ROOT", "/app/media"))
ADDONS_DIR      = Path(os.getenv("ADDONS_DIR", "/addons"))

RIGS_ROOT.mkdir(parents=True, exist_ok=True)
ANIMATIONS_ROOT.mkdir(parents=True, exist_ok=True)

app = FastAPI(title="RiggingService", version="1.0.0")


def _run_blender(script: Path, args: List[str], timeout: int = 600) -> str:
    cmd = [BLENDER_BIN, "-b", "--python", str(script), "--"] + args
    LOG.info("blender exec: %s", " ".join(shlex.quote(c) for c in cmd))
    t0 = time.time()
    try:
        proc = subprocess.run(cmd, check=False, capture_output=True, text=True, timeout=timeout)
    except subprocess.TimeoutExpired as ex:
        raise HTTPException(504, f"Blender script timed out after {timeout}s: {script.name}") from ex
    dt = time.time() - t0
    LOG.info("blender exit=%d in %.1fs", proc.returncode, dt)
    if proc.returncode != 0:
        tail = (proc.stdout or "")[-2000:] + "\n--- stderr ---\n" + (proc.stderr or "")[-2000:]
        raise HTTPException(500, f"Blender script failed ({script.name}): {tail}")
    return proc.stdout


@app.get("/healthz")
def healthz():
    blender_ok = Path(BLENDER_BIN).exists()
    addons_present = []
    if ADDONS_DIR.is_dir():
        addons_present = sorted(p.name for p in ADDONS_DIR.glob("*.zip"))
    return {
        "ok": True,
        "blender": blender_ok,
        "blenderBin": BLENDER_BIN,
        "addonsDir": str(ADDONS_DIR),
        "addonsZips": addons_present,
        "scriptsDir": str(SCRIPTS_DIR),
    }


# ── /rig/auto-rig ───────────────────────────────────────────────────────────
class AutoRigRequest(BaseModel):
    meshPath: str = Field(..., description="Container path to source mesh (.fbx/.obj/.glb).")
    characterId: str
    isHumanoid: bool = True
    name: Optional[str] = None


class AutoRigResponse(BaseModel):
    characterId: str
    riggedBlendPath: str
    durationSec: float


@app.post("/rig/auto-rig", response_model=AutoRigResponse)
def auto_rig(req: AutoRigRequest):
    if not Path(req.meshPath).exists():
        raise HTTPException(400, f"meshPath not found: {req.meshPath}")
    out_dir = RIGS_ROOT / req.characterId
    out_dir.mkdir(parents=True, exist_ok=True)
    out_blend = out_dir / f"{req.characterId}.rigged.blend"

    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "auto_rig.py", [
        "--mesh", req.meshPath,
        "--out", str(out_blend),
        "--character-id", req.characterId,
        "--humanoid", "true" if req.isHumanoid else "false",
    ], timeout=900)
    return AutoRigResponse(
        characterId=req.characterId,
        riggedBlendPath=str(out_blend),
        durationSec=time.time() - t0,
    )


# ── /rig/retarget ───────────────────────────────────────────────────────────
class RetargetRequest(BaseModel):
    riggedBlendPath: str
    mixamoFbxPath: str
    animationId: str
    characterId: str


class RetargetResponse(BaseModel):
    characterId: str
    animationId: str
    animatedBlendPath: str
    durationSec: float


@app.post("/rig/retarget", response_model=RetargetResponse)
def retarget(req: RetargetRequest):
    for label, p in [("riggedBlendPath", req.riggedBlendPath), ("mixamoFbxPath", req.mixamoFbxPath)]:
        if not Path(p).exists():
            raise HTTPException(400, f"{label} not found: {p}")
    out_dir = ANIMATIONS_ROOT / req.characterId
    out_dir.mkdir(parents=True, exist_ok=True)
    out_blend = out_dir / f"{req.characterId}.{req.animationId}.blend"

    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "retarget.py", [
        "--rig", req.riggedBlendPath,
        "--anim", req.mixamoFbxPath,
        "--out", str(out_blend),
        "--animation-id", req.animationId,
    ], timeout=600)
    return RetargetResponse(
        characterId=req.characterId,
        animationId=req.animationId,
        animatedBlendPath=str(out_blend),
        durationSec=time.time() - t0,
    )


# ── /rig/bake-mp4 ───────────────────────────────────────────────────────────
class BakeRequest(BaseModel):
    animatedBlendPath: str
    frames: List[int] = Field(default_factory=lambda: [1, 120])
    width: int = 1920
    height: int = 1080
    fps: int = 24


class BakeResponse(BaseModel):
    mp4Path: str
    durationSec: float


@app.post("/rig/bake-mp4", response_model=BakeResponse)
def bake_mp4(req: BakeRequest):
    if not Path(req.animatedBlendPath).exists():
        raise HTTPException(400, f"animatedBlendPath not found: {req.animatedBlendPath}")
    if len(req.frames) != 2 or req.frames[0] >= req.frames[1]:
        raise HTTPException(400, "frames must be [start,end] with start<end.")

    out_mp4 = Path(req.animatedBlendPath).with_suffix(".mp4")
    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "bake_mp4.py", [
        "--in", req.animatedBlendPath,
        "--out", str(out_mp4),
        "--start", str(req.frames[0]),
        "--end",   str(req.frames[1]),
        "--width", str(req.width),
        "--height", str(req.height),
        "--fps",   str(req.fps),
    ], timeout=1800)
    return BakeResponse(mp4Path=str(out_mp4), durationSec=time.time() - t0)


# ── /rig/apply-visemes (A.7 / KAN-13) ───────────────────────────────────────
class VisemeCue(BaseModel):
    start: float
    end: float
    value: str  # Rhubarb mouth shape: A B C D E F G H X


class ApplyVisemesRequest(BaseModel):
    rigBlendPath: str
    audioPath: str
    characterId: str
    visemes: List[VisemeCue]
    durationSec: float
    fps: int = 24


class ApplyVisemesResponse(BaseModel):
    characterId: str
    animatedBlendPath: str
    visemesCount: int
    durationSec: float


@app.post("/rig/apply-visemes", response_model=ApplyVisemesResponse)
def apply_visemes(req: ApplyVisemesRequest):
    if not Path(req.rigBlendPath).exists():
        raise HTTPException(400, f"rigBlendPath not found: {req.rigBlendPath}")
    if req.fps <= 0:
        raise HTTPException(400, "fps must be > 0")

    out_dir = ANIMATIONS_ROOT / req.characterId
    out_dir.mkdir(parents=True, exist_ok=True)
    out_blend = out_dir / f"{req.characterId}.lipsync.blend"

    # Visemes are passed as a JSON file rather than a long argv list.
    vis_json = out_dir / f"{req.characterId}.visemes.json"
    vis_json.write_text(json.dumps([v.model_dump() for v in req.visemes]), encoding="utf-8")

    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "apply_visemes.py", [
        "--rig",       req.rigBlendPath,
        "--out",       str(out_blend),
        "--audio",     req.audioPath,
        "--visemes",   str(vis_json),
        "--duration",  str(req.durationSec),
        "--fps",       str(req.fps),
        "--character-id", req.characterId,
    ], timeout=600)

    return ApplyVisemesResponse(
        characterId=req.characterId,
        animatedBlendPath=str(out_blend),
        visemesCount=len(req.visemes),
        durationSec=time.time() - t0,
    )


# ── /rig/seed-humanoid (KAN-34 bootstrap) ───────────────────────────────────
# Procedurally builds a primitive humanoid + Rigify rig and writes it to the
# path the orchestrator's Cinematic3D dispatcher already expects:
#   /app/media/firstmovie/rigging/<characterId>.rigged.blend
# No paid addons, no external mesh inputs — guarantees the pipeline always
# has a real rigged blend on disk for any character id.

class SeedHumanoidRequest(BaseModel):
    characterId: str
    colorR: float = 0.55
    colorG: float = 0.55
    colorB: float = 0.65
    heightMeters: float = 1.8


class SeedHumanoidResponse(BaseModel):
    characterId: str
    riggedBlendPath: str
    durationSec: float


@app.post("/rig/seed-humanoid", response_model=SeedHumanoidResponse)
def seed_humanoid(req: SeedHumanoidRequest):
    if not req.characterId or "/" in req.characterId or ".." in req.characterId:
        raise HTTPException(400, f"invalid characterId: {req.characterId!r}")
    out_dir = MEDIA_ROOT / "firstmovie" / "rigging"
    out_dir.mkdir(parents=True, exist_ok=True)
    out_blend = out_dir / f"{req.characterId}.rigged.blend"

    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "seed_humanoid.py", [
        "--out", str(out_blend),
        "--character-id", req.characterId,
        "--color-r", str(req.colorR),
        "--color-g", str(req.colorG),
        "--color-b", str(req.colorB),
        "--height",  str(req.heightMeters),
    ], timeout=300)
    if not out_blend.exists():
        raise HTTPException(500, f"seed_humanoid completed but {out_blend} missing on disk.")
    return SeedHumanoidResponse(
        characterId=req.characterId,
        riggedBlendPath=str(out_blend),
        durationSec=time.time() - t0,
    )
