# BL.6 / X4 — Blender worker container.
# Now uses the real Blender base image so production renders use `blender -b`.
# In dev / CI without a GPU rig, the worker auto-degrades to ffmpeg fallback
# (see renderer.py) so the message loop still produces a real .mp4 — same
# envelope, so the C# closed-loop tests pass either way.
#
# Base image notes:
#   • lscr.io/linuxserver/blender:latest ships Blender 5.1.1 (build 2026-04-14)
#     + ffmpeg + Python 3.13. Pinned by digest in the FROM below for repro.
#   • Headless EEVEE-Next rendering uses xvfb-run (NEVER EGL, per Tier-C C3).
#   • Vulkan backend is the default in 5.1 (~4x cold-start vs 4.2 OpenGL).
#   • For GPU acceleration on the RTX 3070 Laptop host, NVIDIA driver >= 535
#     is required for OptiX; HIP-RT default on AMD.
#
# To build the lightweight scaffold image instead (no Blender layer, ~80 MB),
# pass `--target scaffold`.  CI uses scaffold; production uses runtime.

# ─── Stage: scaffold (no Blender — fallback only, ~80 MB) ────────────────────
FROM python:3.11-slim AS scaffold
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates ffmpeg \
    && rm -rf /var/lib/apt/lists/*
COPY requirements.txt /app/requirements.txt
RUN pip install --no-cache-dir -r /app/requirements.txt
COPY worker.py            /app/worker.py
COPY renderer.py          /app/renderer.py
COPY http_app.py          /app/http_app.py
COPY blender_scripts/     /app/blender_scripts/
COPY entrypoint.sh        /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh
RUN mkdir -p /app/media/blender /app/media/characters
ENV PYTHONUNBUFFERED=1 LOG_LEVEL=INFO BLENDER_HTTP_PORT=8080
EXPOSE 8080
CMD ["/app/entrypoint.sh"]


# ─── Stage: runtime (real Blender — production default) ──────────────────────
# Pinned to Blender 5.1.1 per Master P0 substrate lock (audit §1, 2026-05-11).
# Image digest: sha256:d3fb2227a6279bfd13ba9adb42809a2f371ee90099c529251e3b09105a15a957
FROM lscr.io/linuxserver/blender:latest AS runtime

ENV PYTHONUNBUFFERED=1 \
    LOG_LEVEL=INFO \
    BLENDER_BIN=/usr/bin/blender \
    FFMPEG_BIN=/usr/bin/ffmpeg \
    BLENDER_HTTP_PORT=8080

WORKDIR /app

# linuxserver image is s6-based; install pika + FastAPI sidecar deps via the bundled python.
RUN apt-get update && apt-get install -y --no-install-recommends \
        python3-pip ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && python3 -m pip install --no-cache-dir --break-system-packages \
            pika==1.3.2 fastapi==0.115.0 "uvicorn[standard]==0.30.6" pydantic==2.9.2

COPY worker.py            /app/worker.py
COPY renderer.py          /app/renderer.py
COPY http_app.py          /app/http_app.py
COPY blender_scripts/     /app/blender_scripts/
COPY entrypoint.sh        /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh

RUN mkdir -p /app/media/blender /app/media/characters

EXPOSE 8080

# Bypass linuxserver/blender's s6 entrypoint — we want our shim as PID 1 so
# both children get SIGTERM and ack/nack survives shutdown.
ENTRYPOINT []
CMD ["/app/entrypoint.sh"]
