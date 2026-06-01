# BL.9 — Blender Render Pipeline Live Smoke Runbook

**Purpose** — operator-driven validation of the Blender render path end-to-end against running infra (`rabbitmq` + `cinematic-render` + `blender-worker`). Closes BL.9 in `BHARAT_PIPELINE_TRACKER.md` §3.

**Sister-of-pattern** — RQ.9 (`RENDER_QUEUE_SMOKE_RUNBOOK.md`), AI.10 (`AI_SMOKE_RUNBOOK.md`). The contract layer is locked separately by `tests/IntegrationTests/BlenderJobClosedLoopSmokeTests.cs` — that runs every build with no infra. **This runbook validates only what the in-process test fundamentally cannot**: the AMQP wire, the Python worker's pika consumer (BL.6), the FS handoff (`bharat_media/blender/`), and the planner's queue-health probe under real load.

---

## Pre-requisites

```powershell
# 1. Stack up (Blender profile is opt-in — adds 1.2 GB Blender base layer)
docker compose --profile blender up -d rabbitmq postgres cinematic-render blender-worker

# 2. Verify all 4 reachable
docker compose ps
# Expect: rabbitmq (15672 healthy), postgres (5432 healthy),
#         cinematic-render (8085 listening), blender-worker (logs "consuming blender-worker.scene")
```

**Verify the wire on RabbitMQ Management UI** (`http://localhost:15672`, guest/guest):
- Exchange `blender` (topic, durable) exists.
- Queues `blender-worker.scene` + `blender-worker.character` exist with consumer count ≥ 1.
- Bindings: `blender.render.scene.requested` → `blender-worker.scene`, `blender.render.character.requested` → `blender-worker.character`.

---

## Scenario A — Auto-directed Panchatantra story renders end-to-end

**Goal**: a complexity-gated job picks `BlenderAutoDirected`, the worker consumes the command, completes, and the TCS roundtrip resolves with the MP4 path on disk.

### Steps

```powershell
# 1. Submit a Panchatantra story (4 scenes, complexity 0.85 — over the 0.75 gate)
$body = @{
  storyTitle = "The Lion and the Mouse";
  scriptText = (Get-Content -Raw .\samples\panchatantra-lion-mouse.txt);
  primaryLanguage = "english";
  renderMode = "auto";  # planner picks based on complexity + queue health
  forceComplexity = 0.85
} | ConvertTo-Json
$resp = Invoke-RestMethod -Method POST -Uri http://localhost:8080/api/jobs -ContentType application/json -Body $body
$jobId = $resp.jobId
Write-Host "JobId = $jobId"

# 2. Watch RabbitMQ Management UI: blender-worker.scene queue gets exactly 4 messages,
#    drains to 0 within ~ETA × 1.15 (no redelivery, no DLQ).

# 3. Tail blender-worker logs
docker compose logs -f --tail 50 blender-worker
# Expect 4 lines like:
#   [BlenderWorker] received blender.render.scene.requested JobId=... Scene=1
#   [BlenderWorker] published blender.job.completed JobId=... Scene=1 OutputMp4Path=/media/blender/jobs/{jobId}/scene-1.mp4

# 4. Confirm planner picked Blender (not 2.5D fallback)
docker compose exec postgres psql -U postgres -d bharat -c `
  "SELECT decision_source, decision_mode, confidence FROM render_decisions WHERE job_id = '$jobId';"
# Expect: decision_source='complexity-gate', decision_mode='BlenderAutoDirected', confidence=0.70
```

### Pass criteria

- ✅ `decision_source = complexity-gate` AND `decision_mode = BlenderAutoDirected`
- ✅ All 4 scenes resolve to MP4s under `bharat_media/blender/jobs/{jobId}/scene-N.mp4`
- ✅ Wall-time ≤ ETA P90 × 1.15
- ✅ Zero `blender.job.failed` events on the bus
- ✅ Zero deliveries to `blender-worker.scene.dlq`

---

## Scenario B — Worker dies mid-job → next job demotes to 2.5D

**Goal**: prove the BL.8 health probe wires through to the planner so a downed worker doesn't strand jobs in the queue forever; the user sees the `"rendered in 2.5D"` banner instead of a hung progress bar.

### Steps

```powershell
# 1. Submit Job A (Blender) and let it finish normally.
# 2. While Job A's last scene is rendering, kill the worker:
docker compose kill blender-worker
# Job A's last scene will time out → blender.job.failed via the saga's deadline timer (RELI.8).

# 3. Submit Job B with the SAME complexity (0.85). Probe RabbitMQ Management API at the moment of submit:
$health = Invoke-RestMethod -Uri "http://guest:guest@localhost:15672/api/queues/%2F/blender-worker.scene"
$health.consumers   # expect 0
$health.messages    # expect ≥ 1 (Job A's stranded scene)

# 4. Job B's planner consults IBlenderQueueHealthProbe → returns 0.0 (no consumers + queue depth > 20 OR no consumers regardless).
#    The complexity-gate (rule 4) WAITS for blender-health ≥ 0.5; here it's 0.0, so rule 4 doesn't fire.
#    Rule 5 fires only if JobPreference was Blender — for "auto", rule 6 (default) returns Cinematic2_5D.
#    Verify:
docker compose exec postgres psql -U postgres -d bharat -c `
  "SELECT decision_source, decision_mode, blender_health FROM render_decisions WHERE job_id = '$jobBId';"
# Expect: decision_mode='Cinematic2_5D', blender_health < 0.5

# 5. Restart the worker, re-submit Job B → planner picks BlenderAutoDirected again.
docker compose start blender-worker
```

### Pass criteria

- ✅ With worker down: Job B `decision_mode = Cinematic2_5D` and `blender_health < 0.5`
- ✅ User-facing API response carries banner string `"Blender unavailable — rendered in 2.5D"`
- ✅ No Job-B scenes published to `blender.render.scene.requested` (verify via `messages_published_total` counter on the queue: delta == 0 for the demoted job)
- ✅ With worker restored: next submit picks Blender again (probe transitions back to ≥ 0.5)

---

## Scenario C — Two workers ≈2× faster than one

**Goal**: prove the worker pool actually parallelizes — shared queue with `prefetch=1` means each worker grabs one scene at a time and they fan out cleanly with no double-processing.

### Steps

```powershell
# 1. Single-worker baseline (4-character job, ~30s/scene synthetic stub).
docker compose --profile blender up -d --scale blender-worker=1 blender-worker
$t1 = Measure-Command {
  $resp = Invoke-RestMethod -Method POST -Uri http://localhost:8080/api/jobs -ContentType application/json -Body $singleBody
  while ((Invoke-RestMethod -Uri "http://localhost:8080/api/jobs/$($resp.jobId)").status -ne 'Completed') { Start-Sleep 2 }
}

# 2. Two-worker run (same payload).
docker compose --profile blender up -d --scale blender-worker=2 blender-worker
$t2 = Measure-Command {
  $resp = Invoke-RestMethod -Method POST -Uri http://localhost:8080/api/jobs -ContentType application/json -Body $singleBody
  while ((Invoke-RestMethod -Uri "http://localhost:8080/api/jobs/$($resp.jobId)").status -ne 'Completed') { Start-Sleep 2 }
}

Write-Host "1-worker: $($t1.TotalSeconds)s, 2-worker: $($t2.TotalSeconds)s, speedup: $([math]::Round($t1.TotalSeconds/$t2.TotalSeconds, 2))x"

# 3. Verify no double-processing:
docker compose exec postgres psql -U postgres -d bharat -c `
  "SELECT scene_number, COUNT(*) FROM blender_completions WHERE job_id = '$jobId' GROUP BY scene_number HAVING COUNT(*) > 1;"
# Expect: zero rows (each scene completed exactly once)
```

### Pass criteria

- ✅ Speedup ratio ≥ 1.6× (allows for queue/prefetch/network overhead under the theoretical 2×)
- ✅ Zero scenes completed twice (compound key `(JobId, SceneNumber)` enforces exactly-once delivery to the registered TCS)
- ✅ Both workers' logs show interleaved scene assignments (worker-1 gets scenes 1+3, worker-2 gets scenes 2+4 — exact pairing varies by timing, but each worker MUST process ≥ 1 scene)

---

## What this runbook does NOT cover

Explicitly out-of-scope, queued to future milestones — DO NOT add to this runbook without flipping a tracker row:

- **BL.3** — `render_character.py` Blender Python entrypoint (PNG + glTF output, shape-key wiring). Today the BL.6 worker uses a synthetic stub; the runbook validates the wire path, not the Blender CLI invocation. **Blender-expert task.**
- **BL.4** — `render_scene.py` Blender Python entrypoint (Cycles/Eevee, MP4 output). Same — synthetic stub only. **Blender-expert + GPU-rig task.**
- **BL.5** — 20 parametric character `.blend` files + pose libraries. **Blender-artist task; binary assets, no code dependency.**
- **Persistent SQL job tracking** (`dbo.BlenderJobs`) — deferred to BL.10. Until then, a `cinematic-render` restart loses pending TCS state; saga (`RELI.8 RenderHandoffSaga`) re-publishes from the job-event store.
- **Real Blender resource budgets** — `CostCeilingUsd` enforcement happens worker-side in BL.4 (Cycles uses GPU minutes proxied to USD via the cost meter). The synthetic stub always reports `ActualCostUsd = 0.10m` regardless of input.
- **`Parallax2_5D` render path** — that engine lives in `CinematicRenderService` (depth + multi-plane composer) and is exercised by `RM.*` / Tier-B runbooks. This BL.9 runbook validates the Blender wire only; `Parallax2_5D` jobs never enter the `blender-worker.*` queues.

For the contract-layer guarantees (TCS roundtrip, compound-key isolation, orphaned-event tolerance, planner queue-health gating, `BlenderJobFailedException` carrying structured failure metadata), see **`tests/IntegrationTests/BlenderJobClosedLoopSmokeTests.cs`** — those run on every build with zero infra.
