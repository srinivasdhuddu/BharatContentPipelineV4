# Cinema OS A.6 (KAN-6) — EnvironmentFactoryService.
#
# Procedurally generates Blender environment templates: rigged camera + sun
# light + world HDRI slot + basic geometry, per environment spec JSON.
#
# Endpoints (FastAPI):
#   GET  /healthz                       -> { ok, blender, specs[] }
#   GET  /env/specs                     -> all 15 environment specs
#   GET  /env/specs/{envId}             -> one spec
#   POST /env/build                     -> { templateBlendPath, thumbnailPath }
#         body: { envId, hdriPath?, outputDir? }
#
# Outputs land at /app/media/environments/{envId}/template.blend (+ thumb.png).

import os
import json
import logging
import shlex
import subprocess
import time
from pathlib import Path
from typing import Optional

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

LOG = logging.getLogger("envfactory")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s | %(message)s")

BLENDER_BIN     = os.getenv("BLENDER_BIN", "/usr/bin/blender")
SCRIPTS_DIR     = Path(os.getenv("SCRIPTS_DIR", "/app/blender_scripts"))
SPECS_DIR       = Path(os.getenv("SPECS_DIR",   "/app/specs"))
ENV_ROOT        = Path(os.getenv("ENV_ROOT",    "/app/media/environments"))
ENV_ROOT.mkdir(parents=True, exist_ok=True)

app = FastAPI(title="EnvironmentFactoryService", version="1.0.0")


def load_specs() -> dict:
    specs: dict = {}
    if not SPECS_DIR.is_dir():
        return specs
    for f in SPECS_DIR.glob("*.json"):
        try:
            data = json.loads(f.read_text(encoding="utf-8"))
            specs[data["id"]] = data
        except Exception as ex:                                                  # noqa: BLE001
            LOG.warning("bad spec file %s: %s", f, ex)
    return specs


SPECS = load_specs()
LOG.info("loaded %d environment specs: %s", len(SPECS), sorted(SPECS.keys()))


def _run_blender(script: Path, args: list, timeout: int = 300) -> str:
    cmd = [BLENDER_BIN, "-b", "--python", str(script), "--"] + args
    LOG.info("blender exec: %s", " ".join(shlex.quote(c) for c in cmd))
    t0 = time.time()
    try:
        proc = subprocess.run(cmd, check=False, capture_output=True, text=True, timeout=timeout)
    except subprocess.TimeoutExpired as ex:
        raise HTTPException(504, f"Blender timed out after {timeout}s: {script.name}") from ex
    LOG.info("blender exit=%d in %.1fs", proc.returncode, time.time() - t0)
    if proc.returncode != 0:
        tail = (proc.stdout or "")[-2000:] + "\n--- stderr ---\n" + (proc.stderr or "")[-2000:]
        raise HTTPException(500, f"Blender script failed ({script.name}): {tail}")
    return proc.stdout


@app.get("/healthz")
def healthz():
    return {
        "ok": True,
        "blender": Path(BLENDER_BIN).exists(),
        "blenderBin": BLENDER_BIN,
        "specsCount": len(SPECS),
        "specsDir": str(SPECS_DIR),
        "envRoot": str(ENV_ROOT),
    }


@app.get("/env/specs")
def get_specs():
    return {"count": len(SPECS), "specs": list(SPECS.values())}


@app.get("/env/specs/{env_id}")
def get_spec(env_id: str):
    spec = SPECS.get(env_id)
    if spec is None:
        raise HTTPException(404, f"unknown envId: {env_id}")
    return spec


class BuildRequest(BaseModel):
    envId: str
    hdriPath: Optional[str] = Field(None, description="Container path to default .exr/.hdr (optional).")
    outputDir: Optional[str] = None


class BuildResponse(BaseModel):
    envId: str
    templateBlendPath: str
    thumbnailPath: str
    durationSec: float


@app.post("/env/build", response_model=BuildResponse)
def build(req: BuildRequest):
    spec = SPECS.get(req.envId)
    if spec is None:
        raise HTTPException(404, f"unknown envId: {req.envId}")
    out_dir = Path(req.outputDir) if req.outputDir else ENV_ROOT / req.envId
    out_dir.mkdir(parents=True, exist_ok=True)

    spec_file = out_dir / "_spec.json"
    spec_file.write_text(json.dumps(spec, indent=2), encoding="utf-8")

    blend_out = out_dir / "template.blend"
    thumb_out = out_dir / "thumbnail.png"

    args = [
        "--spec", str(spec_file),
        "--out-blend", str(blend_out),
        "--out-thumb", str(thumb_out),
    ]
    if req.hdriPath and Path(req.hdriPath).exists():
        args += ["--hdri", req.hdriPath]

    t0 = time.time()
    _run_blender(SCRIPTS_DIR / "build_env.py", args, timeout=600)

    return BuildResponse(
        envId=req.envId,
        templateBlendPath=str(blend_out),
        thumbnailPath=str(thumb_out),
        durationSec=time.time() - t0,
    )
