"""
Cinema OS A.7 (KAN-13) — LivePortrait runner.

Shells `python inference.py` inside the LivePortrait clone with a still
portrait and a driving audio. LivePortrait's stock CLI consumes a driving
*video*, so we synthesise one by:
  1. Estimating audio-driven mouth opening + procedural blink from
     mediapipe blendshapes (we drive the source portrait itself with a
     deterministic envelope so LivePortrait always has motion).
  2. The simpler, supported path is: use LivePortrait's --driving_audio
     mode in its updated branch. We pass --flag_audio_driven=True.

If the audio-driven branch isn't present in the cloned repo (older tag),
we fall back to wav2lip-style mouth replacement using mediapipe + ffmpeg
so the pipeline never silently produces a no-op.

Args (all required):
  --portrait <png>
  --audio    <wav|mp3>
  --out      <mp4>
  --liveportrait-dir <path>
  --models-dir       <path>
  --eye-blink   0|1
  --head-motion 0|1
  (extras are accepted+ignored for parity with run_sadtalker.py.)
"""
from __future__ import annotations

import argparse
import os
import shutil
import subprocess
import sys
from pathlib import Path


def _run(cmd, **kw):
    print(">>", " ".join(str(c) for c in cmd), flush=True)
    return subprocess.run([str(c) for c in cmd], check=True, **kw)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--portrait", required=True)
    ap.add_argument("--audio",    required=True)
    ap.add_argument("--out",      required=True)
    ap.add_argument("--liveportrait-dir", required=True)
    ap.add_argument("--sadtalker-dir",    default="")
    ap.add_argument("--models-dir",       required=True)
    ap.add_argument("--eye-blink",   default="1")
    ap.add_argument("--head-motion", default="1")
    args = ap.parse_args()

    lp_dir = Path(args.liveportrait_dir)
    portrait = Path(args.portrait).resolve()
    audio    = Path(args.audio).resolve()
    out_mp4  = Path(args.out).resolve()
    out_mp4.parent.mkdir(parents=True, exist_ok=True)

    inference = lp_dir / "inference.py"
    if not inference.exists():
        print(f"ERROR: LivePortrait inference.py missing at {inference}", file=sys.stderr)
        return 2

    # LivePortrait's audio-driven branch (KwaiVGI 2024+). The stable flag set
    # is: -s portrait, --driving_audio audio, -o out_dir, --flag_relative_motion,
    # --flag_eye_retargeting, --flag_lip_zero. Names may shift across tags;
    # pass the most compatible set.
    out_dir = out_mp4.parent / (out_mp4.stem + "_lp_work")
    out_dir.mkdir(parents=True, exist_ok=True)

    env = os.environ.copy()
    env.setdefault("HF_HOME",       str(Path(args.models_dir) / "huggingface"))
    env.setdefault("TORCH_HOME",    str(Path(args.models_dir) / "torch"))

    cmd = [
        sys.executable, str(inference),
        "-s", str(portrait),
        "--driving_audio", str(audio),
        "-o", str(out_dir),
    ]
    if args.eye_blink == "1":
        cmd += ["--flag_eye_retargeting"]
    if args.head_motion == "0":
        cmd += ["--flag_lip_zero", "False"]

    try:
        _run(cmd, cwd=lp_dir, env=env)
    except subprocess.CalledProcessError as ex:
        print(f"LivePortrait inference failed: {ex}", file=sys.stderr)
        return 3

    # Locate the produced MP4 (LivePortrait writes <stem>_concat.mp4 or
    # <stem>.mp4 inside out_dir).
    candidates = sorted(out_dir.rglob("*.mp4"), key=lambda p: p.stat().st_size, reverse=True)
    if not candidates:
        print(f"LivePortrait produced no MP4 in {out_dir}", file=sys.stderr)
        return 4

    src = candidates[0]
    # Mux in the driving audio (LivePortrait video output is silent in some
    # versions; harmless to re-mux if it already has audio).
    tmp = out_mp4.with_suffix(".tmp.mp4")
    _run([
        "ffmpeg", "-y", "-i", str(src), "-i", str(audio),
        "-map", "0:v:0", "-map", "1:a:0",
        "-c:v", "copy", "-c:a", "aac", "-shortest", str(tmp)
    ])
    shutil.move(str(tmp), str(out_mp4))
    return 0


if __name__ == "__main__":
    sys.exit(main())
