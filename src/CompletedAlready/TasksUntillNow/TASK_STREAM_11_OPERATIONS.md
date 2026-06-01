# TASK — Stream 11 · Operations & Telemetry

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 11](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §2](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | Services layer + infra |
| Phase | ongoing |
| % complete | **~50 %** (Hangfire + OpenTelemetry + Prometheus + Grafana wired; Cinema-specific KPIs absent) |
| Verdict | **PARTIAL** |

## What AIM says is owed

- Cost tracking per film / lane (COST.Bridge ledger).
- Cloud-GPU guardrails (4-layer idle-stop).
- Render-farm integration.
- Performance budgets per tier / stage.
- Real-binary launch infrastructure.
- Cinema-specific dashboards.

## What code shows today

- Hangfire + Sagas + OpenTelemetry + Prometheus + Grafana wired (per `OrchestratorService/About.md`).
- Blender, Piper, FFmpeg launched as real binaries with honest fallback (per `08_HONEST_STATE.md` §2 Phase-A).
- COST.Bridge sink exists in `OrchestratorService` but no per-lane ledger output.
- No 4-layer idle-stop. No render-farm integration. No Cinema-specific dashboards.

## Acceptance criteria

- COST.Bridge writes per-`(film_id, nativity_lane, story_category, beat_id)` cost row with monetary unit + Blake2b receipt.
- 4-layer idle-stop: (1) job-queue empty, (2) GPU util < 5 % for N sec, (3) Hangfire queue idle, (4) explicit watchdog timeout — all gated by signed receipt.
- Performance budgets typed per `(Tier, Stage)` in `SharedLibrary.Telemetry`.
- Cinema dashboard (Grafana JSON checked-in) shows: shots-rendered, deterministic-replays, cost-per-beat, ENS-drift, viseme-mismatch-rate.
- Reason-trace `Ns = "ops.cost.bridge"`, `ops.guardrail.idlestop`.

## Gate

- Charter test suite green.
- One smoke render emits a per-beat cost row + a per-shot Grafana datapoint.
- Idle-stop test: synthetic 30-second idle → guardrail fires + signs the receipt.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/docs/perf-budgets.md`, all 20 runbooks under `_moved/docs/runbooks/*.md` (operational-procedure layer of AIM streams; runbooks for shipped phases are achieved-superseded, runbooks for not-shipped phases are inputs to their owning task file).
