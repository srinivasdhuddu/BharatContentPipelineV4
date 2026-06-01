# Cinema OS Phase X · M.1b.4 (KAN-20) — LipSyncAnimatorService Dockerfile.
#
# CUDA-12 base so torch 2.4.1 can find a working runtime. The Wav2Lip repo and
# checkpoint files are NOT baked into the image — they are bind-mounted from
# the host so operators manage downloads themselves (same pattern as ComfyUI).
#
# Required host layout under ${LIPSYNC_MODELS_PATH} (default
# C:/BharatPipeline/models/lipsync):
#   wav2lip/wav2lip_gan.pth      (Rudrabha/Wav2Lip release)
#
# Required host layout under ${LIPSYNC_REPO_PATH} (default
# C:/BharatPipeline/Wav2Lip):
#   git clone https://github.com/Rudrabha/Wav2Lip
#   (we shell out to its inference.py)

FROM nvidia/cuda:12.1.1-cudnn8-runtime-ubuntu22.04

ENV DEBIAN_FRONTEND=noninteractive \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1

RUN apt-get update && apt-get install -y --no-install-recommends \
        python3.10 python3-pip python3.10-venv \
        ffmpeg git wget ca-certificates \
    && ln -sf /usr/bin/python3.10 /usr/bin/python \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY requirements.txt /app/requirements.txt
RUN pip install --upgrade pip \
    && pip install --extra-index-url https://download.pytorch.org/whl/cu121 \
        -r /app/requirements.txt

COPY app.py /app/app.py

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=10s --retries=10 --start-period=60s \
  CMD python -c "import urllib.request,sys; sys.exit(0 if urllib.request.urlopen('http://localhost:8080/healthz').status==200 else 1)"

CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8080"]
