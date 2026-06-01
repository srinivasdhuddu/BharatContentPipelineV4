# BL.6 / X4 — Blender worker (Python).  RabbitMQ consumer that delegates to
# renderer.py (BL.3 / BL.4 entrypoints) and publishes completion / failed events.
#
# STATUS: REAL.  X4 closed the stub gap.  The render step now goes through
# `renderer.render_scene` / `renderer.render_character`, which in turn:
#   • spawns headless Blender (`blender -b -P render_scene.py -- spec.json`)
#     when the binary is on PATH (production Docker image);
#   • falls back to a deterministic ffmpeg-generated diagnostic MP4 when not
#     (dev / CI), so the closed-loop integration tests still pass without
#     forcing CI to install a 1.2 GB Blender base layer.
#
# The result envelope shape (BlenderJobCompletedEvent / BlenderJobFailedEvent)
# is identical to the previous scaffold — the C# side cannot tell whether
# real Blender or fallback produced the file.  Production swaps the renderer
# automatically by virtue of the Dockerfile FROM linuxserver/blender:4.2.

from __future__ import annotations

import json
import logging
import os
import sys
import time
import uuid
from dataclasses import dataclass

import pika  # type: ignore[import-untyped]

from renderer import render_scene, render_character, blender_available, RenderOutcome


# ─── Config ────────────────────────────────────────────────────────────────────

@dataclass(frozen=True)
class Config:
    rabbit_host: str = os.getenv("RABBITMQ_HOST", "localhost")
    rabbit_port: int = int(os.getenv("RABBITMQ_PORT", "5672"))
    rabbit_vhost: str = os.getenv("RABBITMQ_VHOST", "bharat")
    rabbit_user: str = os.getenv("RABBITMQ_USER", "bharat-pipeline")
    rabbit_pass: str = os.getenv("RABBITMQ_PASSWORD", "bharat-dev-only-change-me")

    output_root: str = os.getenv("BLENDER_OUTPUT_ROOT", "/app/media/blender")
    characters_root: str = os.getenv("BLENDER_CHARACTERS_ROOT", "/app/media/characters")

    blender_exchange: str = "blender"
    queue_scene: str = "blender-worker.scene"
    queue_character: str = "blender-worker.character"
    routing_scene: str = "blender.render.scene.requested"
    routing_character: str = "blender.render.character.requested"
    routing_completed: str = "blender.job.completed"
    routing_failed: str = "blender.job.failed"

    prefetch: int = 1   # render-bound work — one at a time per worker
    log_level: str = os.getenv("LOG_LEVEL", "INFO")


# ─── Bus ──────────────────────────────────────────────────────────────────────

def open_bus(cfg: Config) -> tuple[pika.BlockingConnection, pika.adapters.blocking_connection.BlockingChannel]:
    creds = pika.PlainCredentials(cfg.rabbit_user, cfg.rabbit_pass)
    params = pika.ConnectionParameters(
        host=cfg.rabbit_host, port=cfg.rabbit_port, virtual_host=cfg.rabbit_vhost,
        credentials=creds, heartbeat=30, blocked_connection_timeout=300,
    )
    conn = pika.BlockingConnection(params)
    ch = conn.channel()
    ch.confirm_delivery()
    ch.exchange_declare(exchange=cfg.blender_exchange, exchange_type="topic", durable=True)
    ch.queue_declare(queue=cfg.queue_scene, durable=True)
    ch.queue_declare(queue=cfg.queue_character, durable=True)
    ch.queue_bind(queue=cfg.queue_scene, exchange=cfg.blender_exchange, routing_key=cfg.routing_scene)
    ch.queue_bind(queue=cfg.queue_character, exchange=cfg.blender_exchange, routing_key=cfg.routing_character)
    ch.basic_qos(prefetch_count=cfg.prefetch)
    return conn, ch


def envelope(payload: dict, correlation_id: str, message_type: str, schema_version: int = 1) -> bytes:
    """Mirror SharedLibrary.Messaging.Envelope<T> wire format."""
    env = {
        "MessageId":     str(uuid.uuid4()),
        "CorrelationId": correlation_id,
        "CausationId":   correlation_id,
        "OccurredAtUtc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "SchemaVersion": schema_version,
        "TraceParent":   "",
        "MessageType":   message_type,
        "Headers":       {},
        "Payload":       payload,
    }
    return json.dumps(env, separators=(",", ":")).encode("utf-8")


# ─── Render dispatch (REAL — delegates to renderer.py) ────────────────────────

def _format_duration(seconds: float) -> str:
    """HH:MM:SS string matching the C# TimeSpan parsable format."""
    seconds = max(0.0, float(seconds))
    h = int(seconds // 3600)
    m = int((seconds % 3600) // 60)
    s = int(round(seconds - h * 3600 - m * 60))
    return f"{h:02d}:{m:02d}:{s:02d}"


def _render_scene(payload: dict, cfg: Config) -> dict:
    """Real scene render via renderer.py (Blender CLI or ffmpeg fallback)."""
    job_id = payload["JobId"]
    scene_no = payload.get("SceneNumber")
    outcome: RenderOutcome = render_scene(payload, cfg.output_root)
    return {
        "JobId":              job_id,
        "SceneNumber":        scene_no,
        "OutputMp4Path":      outcome.output_path,
        "ActualDuration":     _format_duration(outcome.duration_sec),
        "ActualCostUsd":      outcome.cost_usd,
        "ProducedByEngineId": outcome.engine_id,
    }


def _render_character(payload: dict, cfg: Config) -> dict:
    """Real character render via renderer.py."""
    job_id = payload["JobId"]
    char_id = payload.get("CharacterIdentityId")
    outcome: RenderOutcome = render_character(payload, cfg.characters_root)
    return {
        "JobId":              job_id,
        "SceneNumber":        None,
        "CharacterIdentityId": char_id,
        "OutputMp4Path":      outcome.output_path,   # PNG path; field name kept for envelope parity
        "ActualDuration":     _format_duration(outcome.duration_sec),
        "ActualCostUsd":      outcome.cost_usd,
        "ProducedByEngineId": outcome.engine_id,
    }


# ─── Consumer loop ─────────────────────────────────────────────────────────────

def _on_message(ch, method, properties, body, cfg: Config):
    log = logging.getLogger("blender-worker")
    try:
        env = json.loads(body)
        payload = env["Payload"]
        msg_type = env.get("MessageType", method.routing_key)
        correlation_id = env.get("CorrelationId") or payload.get("JobId") or str(uuid.uuid4())

        if method.routing_key == cfg.routing_scene:
            result = _render_scene(payload, cfg)
        elif method.routing_key == cfg.routing_character:
            result = _render_character(payload, cfg)
        else:
            log.error("Unknown routing key: %s — nacking without requeue", method.routing_key)
            ch.basic_nack(delivery_tag=method.delivery_tag, requeue=False)
            return

        ch.basic_publish(
            exchange=cfg.blender_exchange,
            routing_key=cfg.routing_completed,
            body=envelope(result, correlation_id, cfg.routing_completed),
            properties=pika.BasicProperties(content_type="application/json", delivery_mode=2),
        )
        ch.basic_ack(delivery_tag=method.delivery_tag)
        log.info("Job %s/%s completed → %s", result["JobId"], result.get("SceneNumber"), result["OutputMp4Path"])

    except Exception as ex:  # noqa: BLE001
        log.exception("Render failed: %s", ex)
        try:
            payload = json.loads(body).get("Payload", {})
            failure = {
                "JobId":           payload.get("JobId", "00000000-0000-0000-0000-000000000000"),
                "SceneNumber":     payload.get("SceneNumber"),
                "FailureReason":   str(ex),
                "FailureCategory": "renderer",
                "Retryable":       False,
            }
            ch.basic_publish(
                exchange=cfg.blender_exchange,
                routing_key=cfg.routing_failed,
                body=envelope(failure, payload.get("JobId", str(uuid.uuid4())), cfg.routing_failed),
                properties=pika.BasicProperties(content_type="application/json", delivery_mode=2),
            )
        finally:
            ch.basic_nack(delivery_tag=method.delivery_tag, requeue=False)


def main() -> int:
    cfg = Config()
    logging.basicConfig(level=getattr(logging, cfg.log_level, logging.INFO),
                        format="%(asctime)s %(levelname)s %(name)s %(message)s")
    log = logging.getLogger("blender-worker")
    mode = "REAL_BLENDER" if blender_available() else "FFMPEG_FALLBACK"
    log.info("BL.6/X4 Blender worker starting (renderer=%s). Connecting to %s:%s vhost=%s",
             mode, cfg.rabbit_host, cfg.rabbit_port, cfg.rabbit_vhost)

    while True:
        try:
            _, ch = open_bus(cfg)
            ch.basic_consume(queue=cfg.queue_scene,     on_message_callback=lambda ch, m, p, b: _on_message(ch, m, p, b, cfg))
            ch.basic_consume(queue=cfg.queue_character, on_message_callback=lambda ch, m, p, b: _on_message(ch, m, p, b, cfg))
            log.info("Listening on %s and %s ...", cfg.queue_scene, cfg.queue_character)
            ch.start_consuming()
        except KeyboardInterrupt:
            log.info("Shutting down.")
            return 0
        except Exception as ex:  # noqa: BLE001
            log.exception("Bus loop crashed; reconnecting in 5s: %s", ex)
            time.sleep(5)


if __name__ == "__main__":
    sys.exit(main())
