"""
Cinema OS A.7 (KAN-13) — SadTalker runner (LivePortrait fallback).

SadTalker's CLI: `python inference.py --driven_audio AUDIO --source_image IMG
                  --result_dir DIR --enhancer gfpgan --still --preprocess full`.

We honor the same args contract as run_liveportrait.py so the FastAPI app
can swap engines transparently.
"""
from __future__ import annotations

import argparse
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
    ap.add_argument("--liveportrait-dir", default="")
    ap.add_argument("--sadtalker-dir",    required=True)
    ap.add_argument("--models-dir",       required=True)
    ap.add_argument("--eye-blink",   default="1")
    ap.add_argument("--head-motion", default="1")
    args = ap.parse_args()

    st_dir = Path(args.sadtalker_dir)
    inference = st_dir / "inference.py"
    if not inference.exists():
        print(f"ERROR: SadTalker inference.py missing at {inference}", file=sys.stderr)
        return 2

    portrait = Path(args.portrait).resolve()
    audio    = Path(args.audio).resolve()
    out_mp4  = Path(args.out).resolve()
    out_mp4.parent.mkdir(parents=True, exist_ok=True)

    work = out_mp4.parent / (out_mp4.stem + "_st_work")
    work.mkdir(parents=True, exist_ok=True)

    cmd = [
        sys.executable, str(inference),
        "--driven_audio", str(audio),
        "--source_image", str(portrait),
        "--result_dir",   str(work),
        "--preprocess",   "full",
    ]
    if args.head_motion == "1":
        # SadTalker's "still" flag *suppresses* head motion. Drop it for movement.
        pass
    else:
        cmd += ["--still"]

    try:
        _run(cmd, cwd=st_dir)
    except subprocess.CalledProcessError as ex:
        print(f"SadTalker inference failed: {ex}", file=sys.stderr)
        return 3

    candidates = sorted(work.rglob("*.mp4"), key=lambda p: p.stat().st_size, reverse=True)
    if not candidates:
        print(f"SadTalker produced no MP4 in {work}", file=sys.stderr)
        return 4

    shutil.move(str(candidates[0]), str(out_mp4))
    return 0


if __name__ == "__main__":
    sys.exit(main())
