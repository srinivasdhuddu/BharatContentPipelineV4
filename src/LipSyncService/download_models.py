# Cinema OS A.7 (KAN-13) — optional model pre-fetch.
#
# Run this once after `docker compose up lipsyncservice` to download
# LivePortrait + SadTalker weights (~5 GB) into /app/models. The service
# also lazy-downloads on first inference if you skip this step.
#
# Usage (inside the container):
#   python3 /app/download_models.py

from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path

MODELS_DIR = Path(os.getenv("MODELS_DIR", "/app/models"))
LIVEPORTRAIT_DIR = Path(os.getenv("LIVEPORTRAIT_DIR", "/opt/LivePortrait"))
SADTALKER_DIR    = Path(os.getenv("SADTALKER_DIR", "/opt/SadTalker"))


def _run(cmd, **kw):
    print(">>", " ".join(str(c) for c in cmd), flush=True)
    subprocess.run([str(c) for c in cmd], check=True, **kw)


def fetch_liveportrait():
    target = MODELS_DIR / "liveportrait"
    target.mkdir(parents=True, exist_ok=True)
    # The KwaiVGI/LivePortrait repo includes a `scripts/download_models.sh`.
    sh = LIVEPORTRAIT_DIR / "scripts" / "download_models.sh"
    if sh.exists():
        _run(["bash", str(sh)], cwd=LIVEPORTRAIT_DIR, env={**os.environ, "MODEL_DIR": str(target)})
    else:
        print(f"  (skipped — {sh} not present in this LivePortrait tag)")


def fetch_sadtalker():
    target = MODELS_DIR / "sadtalker"
    target.mkdir(parents=True, exist_ok=True)
    sh = SADTALKER_DIR / "scripts" / "download_models.sh"
    if sh.exists():
        _run(["bash", str(sh)], cwd=SADTALKER_DIR, env={**os.environ, "CHECKPOINTS_DIR": str(target)})
    else:
        print(f"  (skipped — {sh} not present in this SadTalker tag)")


def main() -> int:
    print("==> LivePortrait weights ...")
    fetch_liveportrait()
    print("==> SadTalker weights ...")
    fetch_sadtalker()
    print("Done. Models live at:", MODELS_DIR)
    return 0


if __name__ == "__main__":
    sys.exit(main())
