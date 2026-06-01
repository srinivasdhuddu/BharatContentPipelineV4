# Phase A — PerformancePlan Consumer E2E (LOCKED PLAN)

**Date:** 2026-05-24 (V6p)
**Trigger:** `brother proceed phase a plan consumer`
**Charter Rule 1:** this plan is locked. No deviation. No `--force`, no `--no-verify`.
**Sourced from:** [TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md](./TASK_PHASE_A_PERFORMANCE_PLAN_E2E.md)
                  + AIM Law 4 + Stream 2 last-15% audit.

## Why Phase A exists (one-line)

AIM Law 4: *"PerformancePlan IR is the only render contract. Render
legs A1–A5 never receive free-form input."* Today the A1..A5 legs
(BlenderRunner / ActionScriptEmitter / PiperRunner / FfmpegMuxer /
SeedAssetLibrary) accept raw `(jobId, text, fixedUtcIso)` via
`PhaseAEndToEndSmoke.Run`. **Stream 2's last 15%** is wiring a signed
`UpcPerformancePlanReceipt` through a verifying consumer before any
leg is touched, and capturing a counterfactual receipt for the
2nd-best ladder leg per Law-1 "no illusion".

## Sub-steps (deterministic order)

| # | Sub-step | Definition of Done | Lock-gate facts |
|---|---|---|---|
| **A.1** | `RenderDispatchPlan` sealed record + `CounterfactualRenderReceipt` sealed record + their NES-pattern signers under `src/SharedLibrary/Intelligence/Upc/V1/Dispatch/`. Ns `cinema.upc.dispatch` + `cinema.upc.counterfactual`. | Build clean; signer Assemble/Sign/Verify roundtrip works under charter triple (D=2753, E=17, N=3233); 7 fact unit tests in IntegrationTests passing | (folded into A.4) |
| **A.2** | `PerformancePlanConsumerService` pure-static under `src/SharedLibrary/Intelligence/Upc/V1/Consumer/`. Ns `upc.plan.consumer`. Takes `(UpcPerformancePlanReceipt, BigInteger e, BigInteger n)` → verifies signature FIRST → throws with `upc.plan.consumer\|signature-invalid` on tamper → projects deterministically to `RenderDispatchPlan` (hashes echo PlanHashBlake2b + per-leg input hashes). | Build clean; tamper test passes; deterministic projection test passes (same plan → same dispatch hash) | G_PHA_1..G_PHA_5 |
| **A.3** | New overload `PhaseAEndToEndSmoke.RunFromPlan(UpcPerformancePlanReceipt signedPlan, BigInteger e, BigInteger n, ...)` that calls consumer, then drives A1..A5 from `RenderDispatchPlan`, then emits a `RenderHandoffReceipt` with `InputPlanHashBlake2b` echoing the plan hash. Existing `Run` overload preserved (back-compat). | Build clean; deterministic-witness test: same signed plan → byte-identical `RenderHandoffReceipt` (sans timestamps) | G_PHA_6..G_PHA_8 |
| **A.4** | `tests/StackDiscipline/PhaseAPlanConsumerLockGate.cs`. Env `RUN_PHASE_A_PLAN_CONSUMER_LOCK=1`. Ns `phase-a.plan-consumer.lock`. ≥10 facts. | All gate tests pass with env flag set; honest-skip when unset | ≥10 G_PHA facts |
| **A.5** | Saga touchpoint: extend `RenderHandoffSaga` with an explicit `ConsumePerformancePlan` saga step (still RM.6-deferred for real outbox emission, but invocable + verifiable in unit test). Add `PlanHashBlake2b` field to `RenderHandoffState`. | Build clean; unit test asserts saga step refuses tampered plan and accepts signed plan | G_PHA_9..G_PHA_10 |

## Out of scope for this session (honest)

- `PhaseAPlanConsumerE2ELiveTests` (env `RUN_REAL_BINARIES=1 +
  RUN_PHASE_A_PLAN_E2E=1`) — requires real Blender/Piper/Ffmpeg
  binaries. Will ship as honest-skip stub; full E2E lives behind
  POC trigger (`brother proceed poc thirty seconds`).
- RM.6 saga outbox wiring to VideoLab ingest — A.5 stops at
  invocable saga step, does NOT emit outbox messages. RM.6 is the
  POC trigger's territory.

## Charter Rule 13 surveillance

Both new src/ folders (`Upc/V1/Dispatch/`, `Upc/V1/Consumer/`) live
under the existing allow-prefix `src/SharedLibrary/Intelligence/`
which the analyzer already permits (path normalisation handles it).
No new allow-list entries required. Forbidden literals do not appear
in the new code (verified by build-time BCO001 analyzer).

## Verdict criteria (truthful, no inflation)

- Build clean (0 errors) — required.
- All Phase A lock-gate tests green with `RUN_PHASE_A_PLAN_CONSUMER_LOCK=1`.
- All Phase U gates still green (regression check).
- 0 new BCO001 warnings introduced.
- Live E2E honestly **NOT** run (no real binaries on this machine);
  noted explicitly.

## Trigger ladder after this phase

1. `brother proceed firstmovie quarantine` — row 3
2. `brother proceed poc thirty seconds` — row 4 (Charter-Rule-12 recommendation)
