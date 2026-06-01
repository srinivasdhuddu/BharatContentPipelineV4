# DepthService — Depth Anything V2 sidecar for Cinema OS A.4.
# CUDA 12.1 base; small enough for the RTX 3070 Laptop 8GB alongside ComfyUI.
FROM pytorch/pytorch:2.4.0-cuda12.1-cudnn9-runtime

ENV PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1 \
    HF_HOME=/models/hf \
    TRANSFORMERS_CACHE=/models/hf

WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY app.py .
EXPOSE 8080
CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8080"]
