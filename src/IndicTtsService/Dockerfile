# IndicTtsService — AI4Bharat Indic-Parler-TTS sidecar.
# CUDA 12.4 cudnn-runtime base. (12.3.x cudnn9 tags were retired upstream;
# 12.4.1 cudnn-runtime-ubuntu22.04 is the closest still-published tag and
# remains compatible with host drivers ≥ 550.)
# The HuggingFace model (~5GB) is downloaded on first use into /root/.cache/huggingface
# which is mounted as a named volume so it persists across container restarts.

FROM nvidia/cuda:12.3.2-cudnn9-runtime-ubuntu22.04

ENV DEBIAN_FRONTEND=noninteractive \
    PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1 \
    HF_HOME=/root/.cache/huggingface \
    INDIC_TTS_DEVICE=cuda \
    INDIC_TTS_DTYPE=bf16

RUN apt-get update && apt-get install -y --no-install-recommends \
        python3.11 python3.11-venv python3-pip git ffmpeg \
        libsndfile1 ca-certificates \
    && rm -rf /var/lib/apt/lists/*

RUN ln -sf /usr/bin/python3.11 /usr/bin/python && \
    ln -sf /usr/bin/python3.11 /usr/bin/python3

WORKDIR /app
COPY requirements.txt /app/requirements.txt
# Pin torch to a CUDA 12.1 build (host driver 546.30 supports CUDA ≤ 12.3, and
# the cu121 wheel is binary-compatible). Install torch first so parler-tts
# picks it up and does not pull a CUDA-13 wheel via its own deps.
RUN pip install --no-cache-dir --upgrade pip && \
    pip install --no-cache-dir --index-url https://download.pytorch.org/whl/cu121 \
        torch==2.4.0 torchaudio==2.4.0 && \
    pip install --no-cache-dir -r /app/requirements.txt

COPY app.py /app/app.py

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --retries=10 \
    CMD curl -fsS http://localhost:8080/healthz || exit 1

CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8080"]
