# Cinema OS A.5 (KAN-8) — RiggingService.
#
# Dockerfile builds a real Blender container with Auto-Rig Pro pre-installed.
#
# Inputs the host operator must provide (bind-mounted, NOT baked into the image
# so the licensed zips never enter git or any registry):
#
#   /addons/auto_rig_pro_3.78.10.zip   (paid — Superhive purchase)
#   /addons/rig_tools_3.77.34.zip      (paid — Superhive purchase, runtime companion)
#   /addons/AI_linux_1.20.zip          (paid — Smart auto-detect ML model, Linux build)
#   /addons/proxy_picker_1.1.10.zip    (free with bundle, optional UI helper)
#
# Mount path -> host: C:\BharatPipeline\blender_addons -> /addons
#
# At startup, install_addons.py walks /addons and runs:
#   bpy.ops.preferences.addon_install(filepath=...)
#   bpy.ops.preferences.addon_enable(module=...)
#   bpy.ops.wm.save_userpref()
# Idempotent: if already installed, the call is a no-op.
#
# ─────────────────────────────────────────────────────────────────────────────
# Blender 5.1.1 substrate (Master P0 audit §1, 2026-05-11).
# Digest: sha256:d3fb2227a6279bfd13ba9adb42809a2f371ee90099c529251e3b09105a15a957
FROM lscr.io/linuxserver/blender:latest

ENV PYTHONUNBUFFERED=1 \
    LOG_LEVEL=INFO \
    BLENDER_BIN=/usr/bin/blender \
    PIP_BREAK_SYSTEM_PACKAGES=1 \
    PORT=8080

# Blender's bundled Python is at /config/.../python; we host the FastAPI app
# in system Python and shell out to `blender -b -P` for rigging work.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl ffmpeg python3 python3-pip python3-venv \
        libgl1 libglu1-mesa libxi6 libxrender1 libxxf86vm1 libxfixes3 \
        libxkbcommon0 libsm6 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY requirements.txt /app/requirements.txt
RUN pip3 install --no-cache-dir -r /app/requirements.txt

COPY app.py             /app/app.py
COPY install_addons.py  /app/install_addons.py
COPY blender_scripts/   /app/blender_scripts/
COPY entrypoint.sh      /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh

# Inputs / outputs
RUN mkdir -p /addons /app/media/rigs /app/media/animations /app/media/characters

EXPOSE 8080
ENTRYPOINT ["/app/entrypoint.sh"]
