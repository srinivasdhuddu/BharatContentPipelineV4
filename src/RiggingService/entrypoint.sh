#!/usr/bin/env bash
# Cinema OS A.5 — RiggingService entrypoint.
# 1. Install Auto-Rig Pro + Rig Tools + Smart AI + Proxy Picker if not already
#    enabled in Blender's user prefs (idempotent — safe to restart).
# 2. Launch the FastAPI app.
set -euo pipefail

ADDONS_DIR="${ADDONS_DIR:-/addons}"
BLENDER_BIN="${BLENDER_BIN:-/usr/bin/blender}"

echo "[entrypoint] Installing Auto-Rig Pro addons from ${ADDONS_DIR} ..."
if [ -d "$ADDONS_DIR" ] && [ -n "$(ls -A "$ADDONS_DIR" 2>/dev/null || true)" ]; then
    "$BLENDER_BIN" -b --python /app/install_addons.py -- "$ADDONS_DIR" \
        || { echo "[entrypoint] addon install FAILED"; exit 1; }
else
    echo "[entrypoint] WARNING: ${ADDONS_DIR} is empty. Auto-Rig Pro will NOT work."
    echo "[entrypoint] Mount your zips into ${ADDONS_DIR}:"
    echo "[entrypoint]   auto_rig_pro_*.zip, rig_tools_*.zip, AI_linux_*.zip, proxy_picker_*.zip"
fi

echo "[entrypoint] Starting RiggingService on :${PORT:-8080} ..."
exec uvicorn app:app --host 0.0.0.0 --port "${PORT:-8080}"
