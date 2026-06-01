# Cinema OS A.7 (KAN-13) — LipSyncService FastAPI app.
#
# Endpoints:
#   GET  /healthz                                          -> { ok, gpu, rhubarb, liveportrait, sadtalker, models }
#   POST /lipsync/visemes                                  -> { visemes: [{start, end, value}], duration }
#         body: { audioPath, dialogText? }
#   POST /lipsync/2d                                       -> { mp4Path, driftMs, mode, durationSec }
#         body: { characterId, portraitPath, audioPath, mode? = "auto", outputPath?, eyeBlink=true,
#                 headMotion=true, dialogText? }
#   POST /lipsync/3d                                       -> { animatedBlendPath, mp4Path?, driftMs, durationSec }
#         body: { characterId, rigBlendPath, audioPath, riggingServiceUrl, dialogText?, render=false }
#   POST /lipsync/drift-check                              -> { driftMs, ok }
#         body: { videoPath, audioPath, threshMs=100 }
#
# All paths are container paths (typically under /app/media/...).

import json
import logging
import os
import shutil
import subprocess
import time
import uuid
from pathlib import Path
from typing import List, Literal, Optional

import httpx
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

from drift_detector import compute_av_drift_ms

LOG = logging.getLogger("lipsyncservice")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s | %(message)s")

PORT             = int(os.getenv("PORT", "8080"))
MEDIA_ROOT       = Path(os.getenv("MEDIA_ROOT", "/app/media"))
MODELS_DIR       = Path(os.getenv("MODELS_DIR", "/app/models"))
LIVEPORTRAIT_DIR = Path(os.getenv("LIVEPORTRAIT_DIR", "/opt/LivePortrait"))
SADTALKER_DIR    = Path(os.getenv("SADTALKER_DIR", "/opt/SadTalker"))
RHUBARB_BIN      = os.getenv("RHUBARB_BIN", "/usr/local/bin/rhubarb")
SCRIPTS_DIR      = Path(os.getenv("SCRIPTS_DIR", "/app/scripts"))
LIPSYNC_OUT      = Path(os.getenv("LIPSYNC_OUT", "/app/media/lipsync"))

LIPSYNC_OUT.mkdir(parents=True, exist_ok=True)
MODELS_DIR.mkdir(parents=True, exist_ok=True)

app = FastAPI(title="LipSyncService", version="1.0.0")


# ── Health ─────────────────────────────────────────────────────────────────
@app.get("/healthz")
def healthz():
    gpu = False
    try:
        import torch
        gpu = bool(torch.cuda.is_available())
    except Exception:
        pass
    return {
        "ok": True,
        "gpu": gpu,
        "rhubarb": Path(RHUBARB_BIN).exists(),
        "liveportrait": LIVEPORTRAIT_DIR.exists(),
        "sadtalker": SADTALKER_DIR.exists(),
        "modelsDir": str(MODELS_DIR),
        "lipsyncOut": str(LIPSYNC_OUT),
    }


# ── Helpers ────────────────────────────────────────────────────────────────
def _require_file(label: str, path: str) -> Path:
    p = Path(path)
    if not p.exists():
        raise HTTPException(400, f"{label} not found: {path}")
    return p


def _ffprobe_duration_sec(path: Path) -> float:
    out = subprocess.run(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration",
         "-of", "default=noprint_wrappers=1:nokey=1", str(path)],
        capture_output=True, text=True, check=False)
    try:
        return float(out.stdout.strip())
    except Exception:
        return 0.0


def _to_wav(audio_path: Path) -> Path:
    """Rhubarb needs a 16-bit PCM mono WAV. Convert in place if needed."""
    if audio_path.suffix.lower() == ".wav":
        return audio_path
    out = audio_path.with_suffix(".rhubarb.wav")
    if out.exists():
        return out
    subprocess.run(
        ["ffmpeg", "-y", "-i", str(audio_path),
         "-ac", "1", "-ar", "16000", "-acodec", "pcm_s16le", str(out)],
        check=True, capture_output=True)
    return out


# ── /lipsync/visemes ───────────────────────────────────────────────────────
class VisemesRequest(BaseModel):
    audioPath: str
    dialogText: Optional[str] = None


class Viseme(BaseModel):
    start: float
    end: float
    value: str  # Rhubarb mouth shape: A B C D E F G H X


class VisemesResponse(BaseModel):
    visemes: List[Viseme]
    durationSec: float
    audioPath: str


@app.post("/lipsync/visemes", response_model=VisemesResponse)
def visemes(req: VisemesRequest):
    audio = _require_file("audioPath", req.audioPath)
    if not Path(RHUBARB_BIN).exists():
        raise HTTPException(500, f"Rhubarb binary missing at {RHUBARB_BIN}.")

    wav = _to_wav(audio)
    args = [RHUBARB_BIN, "-f", "json", "-q", str(wav)]
    if req.dialogText:
        # Use phonetic recognizer with dialog text -> tighter alignment.
        dlg = wav.with_suffix(".dialog.txt")
        dlg.write_text(req.dialogText, encoding="utf-8")
        args = [RHUBARB_BIN, "-f", "json", "-r", "phonetic", "--dialogFile", str(dlg), "-q", str(wav)]
    try:
        proc = subprocess.run(args, capture_output=True, text=True, check=False, timeout=180)
    except subprocess.TimeoutExpired:
        raise HTTPException(504, "Rhubarb timed out after 180s.")
    if proc.returncode != 0:
        raise HTTPException(500, f"Rhubarb failed: {proc.stderr[-600:]}")
    try:
        data = json.loads(proc.stdout)
    except Exception as ex:
        raise HTTPException(500, f"Rhubarb output not JSON: {ex}; raw={proc.stdout[:400]}")

    cues = data.get("mouthCues", [])
    visemes = [Viseme(start=c["start"], end=c["end"], value=c["value"]) for c in cues]
    return VisemesResponse(
        visemes=visemes,
        durationSec=float(data.get("metadata", {}).get("duration", _ffprobe_duration_sec(wav))),
        audioPath=str(audio),
    )


# ── /lipsync/2d ────────────────────────────────────────────────────────────
class LipSync2DRequest(BaseModel):
    characterId: str
    portraitPath: str
    audioPath: str
    mode: Literal["auto", "liveportrait", "sadtalker"] = "auto"
    outputPath: Optional[str] = None
    eyeBlink: bool = True
    headMotion: bool = True
    dialogText: Optional[str] = None


class LipSync2DResponse(BaseModel):
    characterId: str
    mp4Path: str
    mode: str
    driftMs: float
    durationSec: float


def _select_2d_engine(portrait: Path, requested: str) -> str:
    if requested != "auto":
        return requested
    # Auto-pick: LivePortrait works best on near-frontal portraits; we
    # detect that via mediapipe face mesh yaw. Fallback to SadTalker for
    # 3/4 angles, profile, or when no face landmark fits.
    try:
        import cv2
        import mediapipe as mp
        img = cv2.imread(str(portrait))
        if img is None:
            return "sadtalker"
        h, w = img.shape[:2]
        face_mesh = mp.solutions.face_mesh.FaceMesh(static_image_mode=True, refine_landmarks=True)
        res = face_mesh.process(cv2.cvtColor(img, cv2.COLOR_BGR2RGB))
        if not res.multi_face_landmarks:
            return "sadtalker"
        lm = res.multi_face_landmarks[0].landmark
        # Crude yaw estimate: nose-tip x vs face center x.
        nose_x = lm[1].x * w
        left  = lm[234].x * w
        right = lm[454].x * w
        center = (left + right) / 2.0
        face_w = right - left if right > left else 1.0
        yaw_norm = abs(nose_x - center) / face_w
        return "liveportrait" if yaw_norm < 0.18 else "sadtalker"
    except Exception as ex:
        LOG.warning("auto-engine detect failed: %s -> sadtalker", ex)
        return "sadtalker"


@app.post("/lipsync/2d", response_model=LipSync2DResponse)
def lipsync_2d(req: LipSync2DRequest):
    portrait = _require_file("portraitPath", req.portraitPath)
    audio    = _require_file("audioPath",    req.audioPath)

    engine = _select_2d_engine(portrait, req.mode)
    LOG.info("2D lipsync engine=%s for %s", engine, req.characterId)

    out_dir = LIPSYNC_OUT / req.characterId
    out_dir.mkdir(parents=True, exist_ok=True)
    out_mp4 = Path(req.outputPath) if req.outputPath else (
        out_dir / f"{req.characterId}_{uuid.uuid4().hex[:8]}.mp4")
    out_mp4.parent.mkdir(parents=True, exist_ok=True)

    t0 = time.time()
    if engine == "liveportrait":
        script = SCRIPTS_DIR / "run_liveportrait.py"
    else:
        script = SCRIPTS_DIR / "run_sadtalker.py"

    args = [
        "python3", str(script),
        "--portrait", str(portrait),
        "--audio",    str(audio),
        "--out",      str(out_mp4),
        "--liveportrait-dir", str(LIVEPORTRAIT_DIR),
        "--sadtalker-dir",    str(SADTALKER_DIR),
        "--models-dir",       str(MODELS_DIR),
        "--eye-blink",   "1" if req.eyeBlink else "0",
        "--head-motion", "1" if req.headMotion else "0",
    ]
    try:
        proc = subprocess.run(args, capture_output=True, text=True, check=False, timeout=1200)
    except subprocess.TimeoutExpired:
        raise HTTPException(504, f"{engine} timed out after 1200s.")
    if proc.returncode != 0:
        tail = (proc.stdout or "")[-1500:] + "\n--- stderr ---\n" + (proc.stderr or "")[-1500:]
        raise HTTPException(500, f"{engine} failed: {tail}")
    if not out_mp4.exists():
        raise HTTPException(500, f"{engine} reported success but no output at {out_mp4}.")

    drift_ms = compute_av_drift_ms(out_mp4, audio)
    if abs(drift_ms) > 100.0:
        # Per acceptance: any clip with >100 ms drift fails the render.
        raise HTTPException(
            422, f"AV drift {drift_ms:.1f} ms exceeds ±100 ms threshold (engine={engine}). Output kept at {out_mp4}.")

    return LipSync2DResponse(
        characterId=req.characterId,
        mp4Path=str(out_mp4),
        mode=engine,
        driftMs=drift_ms,
        durationSec=time.time() - t0,
    )


# ── /lipsync/3d ────────────────────────────────────────────────────────────
class LipSync3DRequest(BaseModel):
    characterId: str
    rigBlendPath: str
    audioPath: str
    riggingServiceUrl: str = Field(..., description="e.g. http://riggingservice:8080")
    dialogText: Optional[str] = None
    render: bool = False
    renderFrames: Optional[List[int]] = None  # [start, end]; defaults to full audio at 24fps.


class LipSync3DResponse(BaseModel):
    characterId: str
    animatedBlendPath: str
    mp4Path: Optional[str]
    visemesCount: int
    driftMs: Optional[float]
    durationSec: float


@app.post("/lipsync/3d", response_model=LipSync3DResponse)
def lipsync_3d(req: LipSync3DRequest):
    rig   = _require_file("rigBlendPath", req.rigBlendPath)
    audio = _require_file("audioPath", req.audioPath)

    t0 = time.time()
    # 1. Visemes via Rhubarb.
    vis_resp = visemes(VisemesRequest(audioPath=str(audio), dialogText=req.dialogText))
    visemes_payload = [v.model_dump() for v in vis_resp.visemes]
    duration_sec = vis_resp.durationSec or _ffprobe_duration_sec(audio)

    # 2. Hand off to RiggingService /rig/apply-visemes.
    body = {
        "rigBlendPath": str(rig),
        "audioPath":    str(audio),
        "characterId":  req.characterId,
        "visemes":      visemes_payload,
        "durationSec":  duration_sec,
        "fps":          24,
    }
    try:
        with httpx.Client(timeout=600.0) as cli:
            r = cli.post(f"{req.riggingServiceUrl.rstrip('/')}/rig/apply-visemes", json=body)
            if r.status_code >= 400:
                raise HTTPException(502, f"RiggingService /apply-visemes failed: {r.status_code} {r.text[:400]}")
            apply_resp = r.json()
    except httpx.HTTPError as ex:
        raise HTTPException(502, f"RiggingService unreachable: {ex}")

    animated_blend = apply_resp["animatedBlendPath"]

    # 3. Optional render to MP4 + drift check.
    mp4_path = None
    drift_ms = None
    if req.render:
        frames = req.renderFrames or [1, max(2, int(duration_sec * 24))]
        try:
            with httpx.Client(timeout=1800.0) as cli:
                r = cli.post(f"{req.riggingServiceUrl.rstrip('/')}/rig/bake-mp4", json={
                    "animatedBlendPath": animated_blend,
                    "frames": frames,
                    "width":  1280,
                    "height": 720,
                    "fps":    24,
                })
                if r.status_code >= 400:
                    raise HTTPException(502, f"RiggingService /bake-mp4 failed: {r.status_code} {r.text[:400]}")
                bake_resp = r.json()
                mp4_path = bake_resp["mp4Path"]
        except httpx.HTTPError as ex:
            raise HTTPException(502, f"RiggingService bake unreachable: {ex}")

        # Mux the audio onto the bake (Blender baked silent).
        muxed = Path(mp4_path).with_suffix(".av.mp4")
        subprocess.run([
            "ffmpeg", "-y", "-i", mp4_path, "-i", str(audio),
            "-c:v", "copy", "-c:a", "aac", "-shortest", str(muxed)
        ], check=True, capture_output=True)
        shutil.move(str(muxed), mp4_path)

        drift_ms = compute_av_drift_ms(Path(mp4_path), audio)
        if abs(drift_ms) > 100.0:
            raise HTTPException(
                422, f"3D AV drift {drift_ms:.1f} ms exceeds ±100 ms. Animated blend kept at {animated_blend}.")

    return LipSync3DResponse(
        characterId=req.characterId,
        animatedBlendPath=animated_blend,
        mp4Path=mp4_path,
        visemesCount=len(visemes_payload),
        driftMs=drift_ms,
        durationSec=time.time() - t0,
    )


# ── /lipsync/drift-check ───────────────────────────────────────────────────
class DriftRequest(BaseModel):
    videoPath: str
    audioPath: str
    threshMs: float = 100.0


class DriftResponse(BaseModel):
    driftMs: float
    ok: bool


@app.post("/lipsync/drift-check", response_model=DriftResponse)
def drift_check(req: DriftRequest):
    video = _require_file("videoPath", req.videoPath)
    audio = _require_file("audioPath", req.audioPath)
    drift_ms = compute_av_drift_ms(video, audio)
    return DriftResponse(driftMs=drift_ms, ok=abs(drift_ms) <= req.threshMs)
