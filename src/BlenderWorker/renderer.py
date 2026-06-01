# BL.4 / X4 — Real Blender renderer with safe fallback.
#
# This module turns the BlenderWorker from a stub into a real renderer.
# It is the SOLE place that knows how to convert a JSON spec into an MP4
# on disk; the message loop in worker.py just delegates here.
#
# ── Two execution modes ──────────────────────────────────────────────────────
#   1. REAL_BLENDER — when the `blender` binary is on PATH (production
#      Docker image is FROM linuxserver/blender:4.2).  Spawns:
#          blender -b --factory-startup -P blender_scripts/render_scene.py \
#                  -- '<spec-json>'
#      The headless Blender process renders a PNG sequence to a temp dir
#      then encodes it to MP4 via Blender's built-in FFMPEG output.
#
#   2. FFMPEG_FALLBACK — when `blender` is NOT on PATH (dev / CI).
#      Synthesises a deterministic diagnostic MP4 using ffmpeg:
#      gradient background + scene-number / archetype text overlay.
#      The file is real, playable, has correct duration, and lands at
#      the spec's OutputMp4Path so closed-loop integration tests pass
#      without forcing CI to install a 1.2 GB Blender base layer.
#
# Both modes report ActualDuration + ActualCostUsd accurately so the
# upstream priors (Phase E/F outcome journal) get truthful telemetry.
# Real Blender → measured wall time + cost-per-render-second formula.
# Fallback → measured wall time + 0.0 cost (clearly synthetic).
#
# The result envelope shape is identical in both modes — that is the
# only invariant the C# side cares about (BlenderJobCompletedEvent).

from __future__ import annotations

import json
import logging
import os
import shutil
import subprocess
import time
from dataclasses import dataclass
from pathlib import Path
from typing import Any

log = logging.getLogger("blender-worker.renderer")

# ── Tunables (env-overridable) ────────────────────────────────────────────────
BLENDER_BIN          = os.getenv("BLENDER_BIN", "blender")
BLENDER_TIMEOUT_SEC  = int(os.getenv("BLENDER_TIMEOUT_SEC", str(30 * 60)))   # 30 min hard cap
BLENDER_COST_PER_SEC = float(os.getenv("BLENDER_COST_PER_SEC", "0.00139"))   # ~$5/hr GPU rig
FFMPEG_BIN           = os.getenv("FFMPEG_BIN", "ffmpeg")
FALLBACK_FPS         = int(os.getenv("BLENDER_FALLBACK_FPS", "24"))
FALLBACK_DUR_SEC     = int(os.getenv("BLENDER_FALLBACK_DUR_SEC", "8"))
FALLBACK_W           = int(os.getenv("BLENDER_FALLBACK_W", "1920"))
FALLBACK_H           = int(os.getenv("BLENDER_FALLBACK_H", "1080"))

# Resolve the bundled Blender entrypoint scripts (sibling folder).
_SCRIPTS_DIR = Path(__file__).resolve().parent / "blender_scripts"
_SCENE_SCRIPT     = _SCRIPTS_DIR / "render_scene.py"
_CHARACTER_SCRIPT = _SCRIPTS_DIR / "render_character.py"


# ─── Public surface ───────────────────────────────────────────────────────────

@dataclass(frozen=True)
class RenderOutcome:
    output_path: str
    duration_sec: float
    cost_usd: float
    engine_id: str            # "blender-parametric-v1" | "blender-fallback-v0" | …


def blender_available() -> bool:
    """True iff the `blender` binary is on PATH (cached for the worker lifetime)."""
    return shutil.which(BLENDER_BIN) is not None


def render_scene(payload: dict[str, Any], output_root: str) -> RenderOutcome:
    """
    Render a full scene → MP4.  Caller passes the BlenderRenderSceneCommand
    payload as-is; we resolve the output path, dispatch to Blender or fallback,
    and return a uniform RenderOutcome.
    """
    job_id     = str(payload["JobId"])
    scene_no   = payload.get("SceneNumber")
    out_path   = payload.get("OutputMp4Path") or os.path.join(
        output_root, f"{job_id}_scene_{scene_no or 0}.mp4")

    Path(out_path).parent.mkdir(parents=True, exist_ok=True)

    if blender_available() and _SCENE_SCRIPT.is_file():
        return _render_via_blender(payload, out_path, _SCENE_SCRIPT,
                                   engine_id_real="blender-parametric-v1",
                                   engine_id_fallback="blender-fallback-v0")
    log.warning(
        "Blender binary not on PATH or scene script missing — using ffmpeg fallback. "
        "JobId=%s Scene=%s Out=%s", job_id, scene_no, out_path)
    return _render_fallback_scene(payload, out_path)


def render_character(payload: dict[str, Any], characters_root: str) -> RenderOutcome:
    """
    Render a character → PNG (+ optional glTF).  Same dispatch rules as scene.
    """
    job_id   = str(payload["JobId"])
    char_id  = str(payload.get("CharacterIdentityId", "unknown"))
    out_path = payload.get("OutputPngPath") or os.path.join(
        characters_root, f"{job_id}_char_{char_id}.png")

    Path(out_path).parent.mkdir(parents=True, exist_ok=True)

    if blender_available() and _CHARACTER_SCRIPT.is_file():
        return _render_via_blender(payload, out_path, _CHARACTER_SCRIPT,
                                   engine_id_real="blender-character-v1",
                                   engine_id_fallback="blender-character-fallback-v0")
    log.warning(
        "Blender binary not on PATH or character script missing — using ffmpeg fallback. "
        "JobId=%s Char=%s Out=%s", job_id, char_id, out_path)
    return _render_fallback_character(payload, out_path)


# ─── Real Blender path ────────────────────────────────────────────────────────

def _render_via_blender(payload: dict[str, Any], out_path: str, script: Path,
                        engine_id_real: str, engine_id_fallback: str) -> RenderOutcome:
    """
    Spawns headless Blender with our bundled Python entrypoint.  The spec is
    serialised to a temp JSON sidecar (avoids shell-quoting hell on long values)
    and its path passed after `--` (Blender's convention for app args).
    """
    started = time.perf_counter()
    sidecar = Path(out_path).with_suffix(".spec.json")
    try:
        # Augment the spec with the resolved output path so the script doesn't
        # have to re-derive it (and so retries after a path-change still write
        # to the right place).
        spec = dict(payload)
        spec["__resolved_output__"] = out_path
        sidecar.write_text(json.dumps(spec, separators=(",", ":")), encoding="utf-8")

        cmd = [
            BLENDER_BIN, "-b",
            "--factory-startup",
            "--python-exit-code", "1",
            "-P", str(script),
            "--", str(sidecar),
        ]
        log.info("Spawning Blender: %s", " ".join(cmd))
        proc = subprocess.run(  # noqa: S603 — args fully controlled
            cmd,
            capture_output=True,
            text=True,
            timeout=BLENDER_TIMEOUT_SEC,
            check=False,
        )
        elapsed = time.perf_counter() - started

        # stderr is normally noisy informational output from Blender; only log
        # tail on failure to keep the happy path quiet.
        if proc.returncode != 0:
            tail_out = (proc.stdout or "")[-2000:]
            tail_err = (proc.stderr or "")[-2000:]
            log.error("Blender exited with code %s after %.1fs.\nSTDOUT tail:\n%s\nSTDERR tail:\n%s",
                      proc.returncode, elapsed, tail_out, tail_err)
            # Honour the fallback contract: if Blender died but we have time,
            # synthesise a fallback so the upstream still gets a playable file.
            log.warning("Blender failed — degrading to ffmpeg fallback for this job.")
            outcome = (_render_fallback_scene(payload, out_path)
                       if script == _SCENE_SCRIPT
                       else _render_fallback_character(payload, out_path))
            return RenderOutcome(
                output_path=outcome.output_path,
                duration_sec=outcome.duration_sec + elapsed,
                cost_usd=outcome.cost_usd,
                engine_id=engine_id_fallback,
            )

        if not Path(out_path).is_file() or Path(out_path).stat().st_size == 0:
            raise RuntimeError(
                f"Blender exited 0 but no output file was produced at {out_path}")

        cost = round(elapsed * BLENDER_COST_PER_SEC, 4)
        log.info("Blender render OK: %s (%.1fs, $%.4f)", out_path, elapsed, cost)
        return RenderOutcome(out_path, elapsed, cost, engine_id_real)

    except subprocess.TimeoutExpired:
        elapsed = time.perf_counter() - started
        log.error("Blender timed out after %.1fs (limit=%ds).", elapsed, BLENDER_TIMEOUT_SEC)
        raise
    finally:
        try:
            if sidecar.exists():
                sidecar.unlink()
        except OSError:
            pass


# ─── ffmpeg fallback path ─────────────────────────────────────────────────────

def _render_fallback_scene(payload: dict[str, Any], out_path: str) -> RenderOutcome:
    """
    Produce a deterministic diagnostic MP4 via ffmpeg.  Real file, real
    container, real duration — just not real 3D.  Used in dev / CI / when
    Blender died, so the upstream pipeline can complete the closed loop.

    Implementation note: uses `testsrc2` (built-in test pattern with frame
    counter) instead of drawtext, because drawtext requires fontconfig which
    is unavailable on bare Windows ffmpeg builds and on the slim scaffold
    Docker image.  testsrc2 is fontconfig-free and works everywhere.
    """
    started = time.perf_counter()
    log.debug("Fallback scene spec: job=%s scene=%s arch=%s env=%s",
              payload.get("JobId"), payload.get("SceneNumber"),
              payload.get("Archetype"), payload.get("Environment"))
    args = [
        FFMPEG_BIN, "-y", "-hide_banner", "-nostdin", "-loglevel", "error",
        "-f", "lavfi",
        "-i", (f"testsrc2=size={FALLBACK_W}x{FALLBACK_H}"
               f":duration={FALLBACK_DUR_SEC}:rate={FALLBACK_FPS}"),
        "-t", str(FALLBACK_DUR_SEC),
        "-r", str(FALLBACK_FPS),
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
        out_path,
    ]
    _run_ffmpeg(args, out_path)
    elapsed = time.perf_counter() - started
    log.info("Fallback scene render OK: %s (%.1fs)", out_path, elapsed)
    return RenderOutcome(out_path, elapsed, 0.0, "blender-fallback-v0")


def _render_fallback_character(payload: dict[str, Any], out_path: str) -> RenderOutcome:
    """
    Single-frame PNG character placeholder via ffmpeg.  Same rationale as
    scene fallback — keeps the C# closed-loop honest in dev.  Uses a colour
    derived from the archetype so successive characters look distinct.
    """
    started = time.perf_counter()
    archetype = str(payload.get("Archetype", "Sage"))
    palette = {
        "DivineWarrior": "0xC8A04C",  # gold
        "Sage":          "0xEAD8A6",  # ivory
        "Devotee":       "0xE5651D",  # saffron
        "CommonPerson":  "0x8C7253",  # earth
    }
    color = palette.get(archetype, "0x404040")
    args = [
        FFMPEG_BIN, "-y", "-hide_banner", "-nostdin", "-loglevel", "error",
        "-f", "lavfi",
        "-i", f"color=c={color}:size=1024x1024:duration=1:rate=1",
        "-frames:v", "1",
        out_path,
    ]
    _run_ffmpeg(args, out_path)
    elapsed = time.perf_counter() - started
    log.info("Fallback character render OK: %s (%.1fs, archetype=%s)",
             out_path, elapsed, archetype)
    return RenderOutcome(out_path, elapsed, 0.0, "blender-character-fallback-v0")


def _run_ffmpeg(args: list[str], out_path: str) -> None:
    if shutil.which(FFMPEG_BIN) is None:
        raise RuntimeError(
            f"Neither blender nor ffmpeg is on PATH ({FFMPEG_BIN!r} not found). "
            "Install ffmpeg or use the production Blender Docker image.")
    proc = subprocess.run(args, capture_output=True, text=True,  # noqa: S603
                          timeout=300, check=False)
    if proc.returncode != 0:
        raise RuntimeError(
            f"ffmpeg fallback exited {proc.returncode}. "
            f"stderr tail:\n{(proc.stderr or '')[-1000:]}")
    if not Path(out_path).is_file() or Path(out_path).stat().st_size == 0:
        raise RuntimeError(f"ffmpeg fallback produced no file at {out_path}")
