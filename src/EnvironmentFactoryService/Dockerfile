# Cinema OS A.6 (KAN-6) — EnvironmentFactoryService.
# Procedural Blender environment template generator. No paid addons required.
# Blender 5.1.1 substrate (Master P0 audit §1, 2026-05-11).
# Digest: sha256:d3fb2227a6279bfd13ba9adb42809a2f371ee90099c529251e3b09105a15a957
FROM lscr.io/linuxserver/blender:latest

ENV PYTHONUNBUFFERED=1 \
    LOG_LEVEL=INFO \
    BLENDER_BIN=/usr/bin/blender \
    PIP_BREAK_SYSTEM_PACKAGES=1 \
    PORT=8080

RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl ffmpeg python3 python3-pip \
        libgl1 libglu1-mesa libxi6 libxrender1 libxxf86vm1 libxfixes3 \
        libxkbcommon0 libsm6 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY requirements.txt /app/requirements.txt
RUN pip3 install --no-cache-dir -r /app/requirements.txt

COPY app.py            /app/app.py
COPY blender_scripts/  /app/blender_scripts/
COPY specs/            /app/specs/

RUN mkdir -p /app/media/environments

EXPOSE 8080
CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8080"]
