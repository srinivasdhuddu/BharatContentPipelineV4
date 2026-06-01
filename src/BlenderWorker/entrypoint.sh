#!/usr/bin/env bash
# KAN-34 — bharat_blender container entrypoint.
# Runs the legacy RabbitMQ worker AND the new Cinematic3D HTTP sidecar
# in one container so the .NET orchestrator can hit blenderworker:8080
# while the procedural scene/character pipeline keeps consuming MQ jobs.
set -euo pipefail

PORT="${BLENDER_HTTP_PORT:-8080}"
HOST="${BLENDER_HTTP_HOST:-0.0.0.0}"

cd /app

echo "[entrypoint] starting Cinematic3D HTTP sidecar on ${HOST}:${PORT}"
python3 -m uvicorn http_app:app --host "${HOST}" --port "${PORT}" --log-level info &
HTTP_PID=$!

echo "[entrypoint] starting RabbitMQ worker"
python3 /app/worker.py &
WORKER_PID=$!

# Forward SIGTERM/SIGINT to both children so docker stop is graceful.
trap 'echo "[entrypoint] stopping"; kill -TERM "${HTTP_PID}" "${WORKER_PID}" 2>/dev/null || true; wait "${HTTP_PID}" "${WORKER_PID}" 2>/dev/null || true; exit 0' TERM INT

# If either child dies, exit so docker restarts the container.
wait -n "${HTTP_PID}" "${WORKER_PID}"
EXIT_CODE=$?
echo "[entrypoint] child exited with ${EXIT_CODE}; tearing down"
kill -TERM "${HTTP_PID}" "${WORKER_PID}" 2>/dev/null || true
wait || true
exit "${EXIT_CODE}"
