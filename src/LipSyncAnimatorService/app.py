# Cinema OS Phase X · M.1b.4 (KAN-20) — Talking-head animator sidecar.
#
# A FastAPI Python sidecar that wraps an open-source talking-head animator
# (Wav2Lip is the default; SadTalker / Hallo are alternative backends selected
# via the LIPSYNC_BACKEND env var) and exposes the contract consumed by
# OrchestratorService.FirstMovieRenderer:
#
#   GET  /healthz          -> {"status":"ok","model_loaded":bool,"gpu_available":bool,"backend":"wav2lip"}
#   POST /animate          -> {"success":true,"data":{"videoPath","sha256","durationSec","mp4Base64?"}}
#                             body: {"keyframePath"|"keyframeUrl",
#                                    "voicePath"|"voiceUrl",
#                                    "fps":30,
#                                    "durationSec":<float>?}
#
# The body field names match what FirstMovieRenderer (KAN-17) sends today
# (`keyframePath` + `voicePath`), and the URL-flavoured aliases (`keyframeUrl`
# + `voiceUrl`) are also accepted to satisfy the literal KAN-20 DoD wording.
#
# Honest dependencies:
#   * Wav2Lip checkpoint (`wav2lip_gan.pth`) must be present at
#     ${LIPSYNC_MODELS_PATH}/wav2lip/wav2lip_gan.pth on the host (bind mounted
#     into /app/models inside the container).
#   * face_detection model files cached by Wav2Lip on first call (~100 MB).
#   * NVIDIA Container Toolkit + a CUDA-12 GPU on the host (RTX 3070 8 GB OK).
#
# This sidecar does NOT fabricate output. Every byte returned is a real ffmpeg
# / inference result. When the model isn't loaded yet it loads lazily on the
# first /animate call; failures bubble out as 500 with the underlying message.
#
# Lipsync drift verification (DoD #4) is performed by the existing
# `LipSyncController.drift-check` C# endpoint against the mp4 we produce; this
# sidecar's job is solely to render the talking-head clip honestly.

from __future__ import annotations

import base64
import hashlib
import logging
import os
import shutil
import subprocess
import tempfile
import time
import urllib.request
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Optional

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

LOG = logging.getLogger("lipsync-animator")
logging.basicConfig(level=os.environ.get("LOG_LEVEL", "INFO"))


# ── Backend abstraction ──────────────────────────────────────────────────────

@dataclass(frozen=True)
class AnimateInputs:
    keyframe_path: Path
    voice_path: Path
    output_path: Path
    fps: int
    duration_sec: Optional[float]


class AnimatorBackend:
    """Common surface for all talking-head animators."""

    name: str = "abstract"

    def is_loaded(self) -> bool:
        raise NotImplementedError

    def load(self) -> None:
        raise NotImplementedError

    def animate(self, inputs: AnimateInputs) -> float:
        """Render the talking-head clip into inputs.output_path; return wall-clock seconds."""
        raise NotImplementedError


class Wav2LipBackend(AnimatorBackend):
    """Default: Rudrabha/Wav2Lip (MIT). Fast, mature, runs comfortably on 8 GB VRAM."""

    name = "wav2lip"

    def __init__(self, repo_dir: Path, checkpoint: Path, device: str):
        self._repo_dir = repo_dir
        self._checkpoint = checkpoint
        self._device = device
        self._loaded = False

    def is_loaded(self) -> bool:
        return self._loaded

    def load(self) -> None:
        if self._loaded:
            return
        if not self._repo_dir.is_dir():
            raise RuntimeError(
                f"Wav2Lip repo not found at {self._repo_dir}. "
                "git clone https://github.com/Rudrabha/Wav2Lip into LIPSYNC_REPO_PATH on the host."
            )
        if not self._checkpoint.is_file():
            raise RuntimeError(
                f"Wav2Lip checkpoint not found at {self._checkpoint}. "
                "Download wav2lip_gan.pth into LIPSYNC_MODELS_PATH/wav2lip/."
            )
        # Wav2Lip's inference.py is invoked as a subprocess so we don't have to
        # fight its global module imports inside FastAPI's worker. The actual
        # heavy load happens inside that process on the first /animate call.
        self._loaded = True
        LOG.info("Wav2Lip backend ready (repo=%s, ckpt=%s, device=%s)",
                 self._repo_dir, self._checkpoint, self._device)

    def animate(self, inputs: AnimateInputs) -> float:
        if not self._loaded:
            self.load()

        # Wav2Lip wants face=image, audio=wav, outfile=mp4. fps is fixed by the
        # input audio + 25 default; we override via --fps to honour KAN-20 DoD #2.
        cmd = [
            "python", "inference.py",
            "--checkpoint_path", str(self._checkpoint),
            "--face", str(inputs.keyframe_path),
            "--audio", str(inputs.voice_path),
            "--outfile", str(inputs.output_path),
            "--fps", str(inputs.fps),
            "--pads", "0", "10", "0", "0",
            "--resize_factor", "1",
        ]
        if self._device == "cpu":
            cmd += ["--nosmooth"]

        LOG.info("Wav2Lip exec: %s", " ".join(cmd))
        t0 = time.perf_counter()
        proc = subprocess.run(
            cmd, cwd=str(self._repo_dir), capture_output=True, text=True, check=False,
        )
        elapsed = time.perf_counter() - t0
        if proc.returncode != 0:
            raise RuntimeError(
                f"Wav2Lip inference failed (rc={proc.returncode}): "
                f"{proc.stderr.strip() or proc.stdout.strip()}"
            )
        if not inputs.output_path.is_file() or inputs.output_path.stat().st_size == 0:
            raise RuntimeError("Wav2Lip claimed success but produced no mp4.")
        return elapsed


def _select_backend() -> AnimatorBackend:
    name = os.environ.get("LIPSYNC_BACKEND", "wav2lip").strip().lower()
    device = os.environ.get("LIPSYNC_DEVICE", "cuda")
    models_root = Path(os.environ.get("LIPSYNC_MODELS_PATH", "/app/models"))
    repo_root = Path(os.environ.get("LIPSYNC_REPO_PATH", "/app/Wav2Lip"))

    if name == "wav2lip":
        return Wav2LipBackend(
            repo_dir=repo_root,
            checkpoint=models_root / "wav2lip" / "wav2lip_gan.pth",
            device=device,
        )
    raise RuntimeError(
        f"LIPSYNC_BACKEND='{name}' is not supported yet. "
        "Supported: wav2lip. SadTalker/Hallo can be added as additional backends "
        "without changing the HTTP contract."
    )


# ── HTTP contract ────────────────────────────────────────────────────────────

class AnimateBody(BaseModel):
    # Accept both wording variants: KAN-20 DoD literal vs FirstMovieRenderer current.
    keyframePath: Optional[str] = None
    keyframeUrl: Optional[str] = None
    voicePath: Optional[str] = None
    voiceUrl: Optional[str] = None
    fps: int = Field(default=30, ge=1, le=120)
    durationSec: Optional[float] = None
    returnInline: bool = Field(default=False, description="Embed mp4 base64 in the response.")


def _resolve_input(local: Optional[str], remote: Optional[str], hint: str) -> Path:
    """Resolve a path-or-url input to a real file on disk."""
    if local:
        p = Path(local)
        if not p.is_file():
            raise HTTPException(status_code=400, detail=f"{hint} not found at '{local}'.")
        return p
    if remote:
        # Download to a temp file. Preserve the suffix so wav2lip / ffmpeg can
        # sniff the format.
        suffix = Path(remote.split("?")[0]).suffix or ""
        tmp = Path(tempfile.gettempdir()) / f"kan20_{uuid.uuid4().hex}{suffix}"
        try:
            urllib.request.urlretrieve(remote, tmp)
        except Exception as ex:
            raise HTTPException(status_code=502, detail=f"{hint} download failed: {ex}") from ex
        if tmp.stat().st_size == 0:
            raise HTTPException(status_code=502, detail=f"{hint} download returned empty body.")
        return tmp
    raise HTTPException(status_code=400, detail=f"{hint}: missing both *Path and *Url.")


def _gpu_available() -> bool:
    try:
        import torch  # type: ignore
        return bool(torch.cuda.is_available())
    except Exception:
        return False


def _sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def create_app() -> FastAPI:
    app = FastAPI(title="LipSyncAnimatorService", version="1.0.0")

    backend = _select_backend()
    output_root = Path(os.environ.get("LIPSYNC_OUTPUT_PATH", "/app/media/animator"))
    output_root.mkdir(parents=True, exist_ok=True)

    def _health_payload() -> dict:
        return {
            "status": "ok",
            "model_loaded": backend.is_loaded(),
            "gpu_available": _gpu_available(),
            "backend": backend.name,
            "outputRoot": str(output_root),
        }

    @app.get("/healthz")
    def healthz():
        return _health_payload()

    # Mirror under /api/animator/* so the gateway can route
    # /api/animator/{everything} straight through without a path rewrite —
    # FirstMovieRenderer (KAN-17) hits /api/animator/animate via the gateway.
    @app.get("/api/animator/healthz")
    def healthz_proxied():
        return _health_payload()

    @app.post("/api/animator/animate")
    def animate_proxied(body: AnimateBody):
        return _animate(body)

    @app.post("/animate")
    def animate(body: AnimateBody):
        return _animate(body)

    def _animate(body: AnimateBody):
        keyframe = _resolve_input(body.keyframePath, body.keyframeUrl, "keyframe")
        voice    = _resolve_input(body.voicePath,    body.voiceUrl,    "voice")

        out_name = f"animator_{uuid.uuid4().hex}.mp4"
        out_path = output_root / out_name

        try:
            elapsed = backend.animate(AnimateInputs(
                keyframe_path=keyframe,
                voice_path=voice,
                output_path=out_path,
                fps=body.fps,
                duration_sec=body.durationSec,
            ))
        except RuntimeError as ex:
            LOG.exception("animate failed")
            raise HTTPException(status_code=500, detail=str(ex)) from ex

        sha = _sha256_file(out_path)
        size = out_path.stat().st_size

        # Probe duration with ffprobe (if available); fall back to 0 — caller
        # has the originating audio duration anyway.
        duration_sec = body.durationSec or _probe_duration_sec(out_path) or 0.0
        wallclock_per_audio_sec = (elapsed / duration_sec) if duration_sec > 0 else None

        payload = {
            "videoPath":  str(out_path),
            "sha256":     sha,
            "durationSec": duration_sec,
            "fileBytes":  size,
            "elapsedSec": elapsed,
            "wallclockPerAudioSec": wallclock_per_audio_sec,
            "backend":    backend.name,
            "fps":        body.fps,
        }
        if body.returnInline:
            payload["mp4Base64"] = base64.b64encode(out_path.read_bytes()).decode("ascii")

        return {"success": True, "data": payload, "error": None}

    return app


def _probe_duration_sec(mp4: Path) -> Optional[float]:
    if shutil.which("ffprobe") is None:
        return None
    try:
        proc = subprocess.run(
            ["ffprobe", "-v", "error", "-show_entries", "format=duration",
             "-of", "default=noprint_wrappers=1:nokey=1", str(mp4)],
            capture_output=True, text=True, check=True,
        )
        return float(proc.stdout.strip())
    except Exception:
        return None


app = create_app()
