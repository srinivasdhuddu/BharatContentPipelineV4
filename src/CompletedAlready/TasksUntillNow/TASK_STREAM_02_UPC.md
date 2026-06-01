# TASK — Stream 2 · UPC (Unified Performance Compiler)

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 2](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §2 (E47)](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Upc.V1` |
| Phase | B+ |
| % complete | **~10 %** (`Assemble(...)` method shipped; compile path against `CinemaOsRequest` not wired) |
| Verdict | **PARTIAL** |

## What AIM says is owed

- `PerformancePlan` IR — signed, canonical-JSON, sealed record, primary-ctor.
- `UnifiedPerformanceCompiler.Compile(CinemaOsRequest, EmotionTensor, AssetManifest) → PerformancePlan`.
- Counterfactual reason-trace (signed branch field): "what would the plan be if axis X were inverted?"
- Refactor Phase A E2E to consume `PerformancePlan` as the cinematic contract (replaces ad-hoc payloads).
- Sign `EmotionTensorHash` + `PerformancePlanHash` into the bundle graph (`ProvenanceClaim`).

## What code shows today

- `E47 UPC.Assemble(storyNodeId, nativityLane, embodimentId, EnsEmotionalTensor, rigCurves, cameraPath, environment, bgmStems, vfxCues, lipsyncCurves)` method exists and is tested.
- `Compile(...)` does **not** exist — there is no compile-time contract that takes `CinemaOsRequest`. **Blocked by Stream 1.**
- No counterfactual branch in any reason-trace today.
- Phase A E2E still does **not** consume a `PerformancePlan`.

## Acceptance criteria

- `PerformancePlan` record sealed, signed, canonical-JSON, deterministic.
- `Compile(...)` is pure-static, deterministic, returns `PerformancePlan + ReasonTrace + CounterfactualBranch`.
- Phase A E2E refactored: A1–A5 consume `PerformancePlan` and **only** `PerformancePlan` (no ad-hoc parameters).
- `ProvenanceClaim` includes `EmotionTensorHash`, `PerformancePlanHash`, `CinemaOsRequestHash`.
- Reason-trace `Ns = "runtime.upc.v1.compile"` plus counterfactual `Ns = "runtime.upc.v1.compile.counterfactual"`.

## Gate

- Charter test suite green.
- Determinism test: same inputs → byte-identical `PerformancePlan` canonical JSON.
- Replay test: stored compile receipt re-verifies after rebuild.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — research memos under `_moved/src/MyBrothersRealHelp/12_DETERMINISM_REASON_TRACE_CONTRACT.md`, `_moved/src/CinemaOSResearch/RealCinemaOS_EmbodiedPerformanceArchitecture.extracted.txt`, `_moved/src/CinemaOSResearch/RealCinemaOS_MasterPlanV2_AmendmentReview.extracted.txt`.
