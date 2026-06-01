# GPU Host Runbook — Blender 5.1 + EEVEE-Next on RTX 3070

> **P1.12 — Locked 2026-05-14.** Operator handoff for the real
> Blender 5.1 + EEVEE-Next render host that backs the Bharat Cinema
> OS pipeline. Reason-trace Ns: `cinema.prelaunch.gpu-host`.
> Signed by `cinema.gpu-host.manifest.v1` (RSA + Blake2b-256).

This runbook documents how the real GPU host is wired today. The
substrate already ships in the repo: `src/BlenderWorker/Dockerfile`
(runtime stage) + `docker-compose.yml` `blenderworker` service.
P1.12 adds a **signed capability manifest** + lint tests that refuse
to let those pins drift without an explicit version bump.

---

## 1. Locked capability matrix (signed)

| Axis | Value | Source |
|------|-------|--------|
| `BlenderVersion`             | `5.1.1`                                | `Dockerfile.runtime` |
| `BlenderImageRef`            | `lscr.io/linuxserver/blender:latest`   | `Dockerfile.runtime` |
| `BlenderBin`                 | `/usr/bin/blender`                     | `Dockerfile.runtime` |
| `RenderEngine`               | `EEVEE-Next`                           | `Dockerfile.runtime` |
| `RenderBackend`              | `Vulkan` (default in Blender 5.1)      | `Dockerfile.runtime` |
| `HeadlessDisplay`            | `xvfb-run` (NEVER EGL — Tier-C C3)     | `Dockerfile.runtime` |
| `ColorPipeline`              | `AgX/Rec.709`                          | `RealtimeRenderPathPlanner` |
| `FfmpegBin`                  | `/usr/bin/ffmpeg`                      | `Dockerfile.runtime` |
| `GpuDeviceDriver`            | `nvidia`                               | `docker-compose.yml` |
| `GpuDeviceCount`             | `1`                                    | `docker-compose.yml` |
| `NvidiaDriverCapabilities`   | `compute,utility`                      | `docker-compose.yml` |
| `MinNvidiaDriver`            | `535` (required for OptiX)             | `Dockerfile.runtime` |
| `GpuModel`                   | `RTX 3070 Laptop`                      | operator host |
| `GpuVramGb`                  | `8`                                    | operator host |

Receipt schema: `cinema.gpu-host.manifest.v1`. Signer Ns:
`cinema.prelaunch.gpu-host`.

---

## 2. Host prerequisites

1. NVIDIA RTX 3070 (Laptop or desktop), ≥ 8 GB VRAM.
2. NVIDIA driver ≥ **535** (required for OptiX; HIP-RT is default on
   AMD but is **not** the locked path).
3. NVIDIA Container Toolkit installed and registered with Docker:
   `docker info | grep -i runtime` should list `nvidia`.
4. Docker Compose v2 with the `compose-spec` `deploy.resources.
   reservations.devices` schema.

Smoke probe:

```pwsh
docker run --rm --gpus all nvidia/cuda:12.4.1-base-ubuntu22.04 nvidia-smi
```

Expected: `NVIDIA-SMI 535.x` or newer, RTX 3070 device row visible.

---

## 3. Bring-up

The `blenderworker` service is **profile-gated** (`--profile blender`)
because the runtime layer adds ~1.2 GB to the image pull.

```pwsh
docker compose --profile blender up -d rabbitmq postgres cinematic-render blenderworker
docker compose --profile blender logs -f blenderworker
```

Expected:
- `consuming blender-worker.scene` and `consuming
  blender-worker.character` lines.
- HTTP sidecar listens on `localhost:5027` (POST `/render/cinematic`).
- `nvidia-smi` inside the container shows the GPU visible:
  `docker exec bharat_blender nvidia-smi`.

---

## 4. Smoke probes

```pwsh
# Probe 1 — Blender version pin
docker exec bharat_blender blender -b --python-expr "import bpy; print(bpy.app.version_string)"

# Probe 2 — EEVEE-Next backend
docker exec bharat_blender blender -b --python-expr `
  "import bpy; bpy.context.scene.render.engine='BLENDER_EEVEE_NEXT'; print(bpy.context.scene.render.engine)"

# Probe 3 — HTTP sidecar
curl -X POST http://localhost:5027/render/cinematic `
  -H 'Content-Type: application/json' `
  -d '{"jobId":"smoke-001","sceneNumber":0,"durationFrames":1}'
```

Each probe is **live-only** (requires real GPU + container running).
Charter / unit tests run the deterministic-fallback path via
`renderer.py` ffmpeg degradation, so the closed-loop contract layer
is fully covered without the GPU.

---

## 5. Charter wiring

- `src/SharedLibrary/RenderEngines/GpuHostCapability.cs` — pure-static
  pin (14 axes). All values match this runbook table 1:1.
- `src/SharedLibrary/Receipts/GpuHostManifestReceipt.cs` — signed
  receipt (`cinema.gpu-host.manifest.v1`).
- `tests/IntegrationTests/GpuHost/GpuHostCapabilityTests.cs` — lint
  tests refuse Dockerfile / compose drift.

---

## 6. Honest Deferrals (Vow-12)

1. **Doc drift, Blender 4.5 vs 5.1.1.** KAN-355
   (`RCOS_JIRA_TRACKER.md`) references `BLENDER_CAPABILITY_AUDIT_2026`
   §8.1.1 with Blender 4.5 EEVEE-Next on Vulkan. The Dockerfile
   pins 5.1.1 per Master P0 substrate lock (audit §1, 2026-05-11)
   and brother's Phase 1 DoD. KAN-343 (INFRA-1) tracks this docs
   reconciliation. **No runtime gap**: the 5.1 image is what
   actually runs. 4.5 references in older planner docs are
   historical and will be reconciled in a follow-up docs sweep.
2. **OptiX vs HIP-RT.** OptiX (NVIDIA) is the locked path. HIP-RT
   is the AMD default in Blender 5.1 but is NOT in scope for this
   pipeline today.
3. **Cycles only for hero formats.** EEVEE-Next is the default for
   F1–F30. Cycles is used only for F13/F14/F18/F20 hero shots; that
   wiring lands at L9 (post-P1.12), not here.
4. **Real OptiX denoising.** The compose service exports
   `NVIDIA_DRIVER_CAPABILITIES=compute,utility` (no `video`) — fine
   for EEVEE-Next + OptiX denoising. Adding NVENC/NVDEC is out of
   scope (P1.15 image hygiene).
5. **Live load testing.** The smoke probes in §4 are operator-side.
   Quality / wall-clock benchmarks for the 13×1×F1 first-output
   target live in Phase 2, not P1.12.

---

## 7. Brother trigger

Verbatim phrase that closes P1.12 once gate review is green:

> `brother lock p1.12 gpu host done`
