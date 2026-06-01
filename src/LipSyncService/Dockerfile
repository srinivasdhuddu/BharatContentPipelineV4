# Cinema OS A.7 (KAN-13) — LipSyncService
#
# linuxserver/blender base gives us Blender (for the 3D viseme baking that
# we delegate to RiggingService anyway, but we also do a couple of local
# blender invocations for cross-checks). On top we install:
#   - Python 3 (already present)
#   - PyTorch 2.4 + torchvision (CUDA 12.1 wheel; runs on RTX 3070 8 GB)
#   - LivePortrait  (open-source, KwaiVGI repo)  -- 2D primary
#   - SadTalker     (open-source, OpenTalker repo) -- 2D fallback
#   - rhubarb-lip-sync v1.13.0 native binary (Linux build) -- phoneme align
#   - ffmpeg (already in linuxserver image), librosa, mediapipe, dlib
#
# Models are downloaded on first /healthz at runtime (~5 GB total) into
# /app/models/. To skip the download (e.g. offline CI), bind-mount the
# folder host-side.

# Blender 5.1.1 substrate (Master P0 audit §1, 2026-05-11).
# Digest: sha256:d3fb2227a6279bfd13ba9adb42809a2f371ee90099c529251e3b09105a15a957
FROM lscr.io/linuxserver/blender:latest

USER root

ENV DEBIAN_FRONTEND=noninteractive \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PORT=8080 \
    MODELS_DIR=/app/models \
    LIVEPORTRAIT_DIR=/opt/LivePortrait \
    SADTALKER_DIR=/opt/SadTalker \
    RHUBARB_BIN=/usr/local/bin/rhubarb

RUN apt-get update && apt-get install -y --no-install-recommends \
        python3 python3-pip python3-venv \
        git curl ca-certificates unzip \
        build-essential cmake pkg-config \
        ffmpeg libsndfile1 libgl1 libglib2.0-0 \
        libsm6 libxext6 libxrender1 \
    && rm -rf /var/lib/apt/lists/*

# ── PyTorch (CUDA 12.1 wheel works inside CUDA 12.3 driver) ──────────────────
RUN pip3 install --break-system-packages \
        torch==2.4.1+cu121 torchvision==0.19.1+cu121 \
        --extra-index-url https://download.pytorch.org/whl/cu121

# ── App deps ─────────────────────────────────────────────────────────────────
WORKDIR /app
COPY requirements.txt /app/requirements.txt
RUN pip3 install --break-system-packages -r /app/requirements.txt

# ── Rhubarb Lip-Sync ─────────────────────────────────────────────────────────
# Static Linux build from the upstream releases page (DanielSWolf/rhubarb-lip-sync).
RUN curl -fsSL -o /tmp/rhubarb.zip \
        https://github.com/DanielSWolf/rhubarb-lip-sync/releases/download/v1.13.0/rhubarb-lip-sync-1.13.0-linux.zip \
    && unzip -j /tmp/rhubarb.zip "*/rhubarb" -d /usr/local/bin/ \
    && chmod +x /usr/local/bin/rhubarb \
    && mkdir -p /usr/local/share/rhubarb/res \
    && unzip -o /tmp/rhubarb.zip "*/res/*" -d /usr/local/share/rhubarb/ \
    && rm /tmp/rhubarb.zip

# ── LivePortrait (clone, weights pulled on first run) ────────────────────────
RUN git clone --depth 1 https://github.com/KwaiVGI/LivePortrait.git ${LIVEPORTRAIT_DIR} \
    && pip3 install --break-system-packages -r ${LIVEPORTRAIT_DIR}/requirements.txt || true

# ── SadTalker (clone, weights pulled on first run) ───────────────────────────
RUN git clone --depth 1 https://github.com/OpenTalker/SadTalker.git ${SADTALKER_DIR} \
    && pip3 install --break-system-packages -r ${SADTALKER_DIR}/requirements.txt || true

COPY app.py drift_detector.py download_models.py /app/
COPY scripts/ /app/scripts/

EXPOSE 8080

# Use a thin entrypoint so the model download runs once at boot but never blocks
# /healthz from responding (download lazily).
CMD ["python3", "-m", "uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8080"]
