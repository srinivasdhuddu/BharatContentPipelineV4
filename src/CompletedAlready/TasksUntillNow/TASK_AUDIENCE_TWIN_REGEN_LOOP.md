# TASK — Audience Twin + Reflective Regeneration Loop (Stream 8 completion)

| Field | Value |
|---|---|
| Source | [11_REMAINING_WORK.md](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) Stream 8 (Reflective Critique & Policy) — currently **~25 %** (NoIllusion contract locked V5l). Subagent audit 2026-05-23 confirmed Audience Twin + regen loop are the missing 75 %. |
| Where | New: `src/SharedLibrary/Intelligence/AudienceTwin/V1/`, `src/SharedLibrary/Intelligence/Regen/V1/`. Touches: ValidationService, OrchestratorService Saga. |
| Phase | **E** (Reflection + Persistence + Narrative) |
| % complete | **0 %** |
| Verdict | **NOT STARTED** |

## Problem statement

[20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md) Phase 21 specifies **Audience Twin** as a *compile-time-only* deterministic predictor of audience emotional trajectory — **no live telemetry, ever**. The pipeline already has:

- ValidationService (6-scorer suite) — signed evaluations of finished beats
- ENS tensor (8-axis) — the input space the Twin reasons about

What is missing:

- The Audience Twin itself: a pure-static `AudienceEmotionalTrajectory.Predict(performancePlan, ensTrajectory)` → signed `PredictedRasaCurve` with counterfactual branch.
- The Regeneration Loop: bounded ≤ 3 iterations where ValidationService's verdict + Twin's predicted curve drive a *deterministic* plan revision (NOT an LLM call).

Without these, Cinema OS is producing output but not reflecting on it — and the inviolable five-CIL-constraints (cognitive layer behind determinism, never in front) require the reflective layer to be proposal-only, scored, signed.

## Inviolable rules

- **Five CIL constraints (never break):** behind determinism, never in front · seed-replayable inference cache · `VL.cog.cil.<axis>` reason-trace + counterfactual on every output · privacy budget integrated (frozen → NaN) · provenance signed.
- **No live telemetry.** Audience Twin is compile-time only — it does not call out, does not receive user data, does not learn between runs.
- **Bounded regen.** Max 3 iterations. Each iteration produces a signed `RegenIterationReceipt` with the delta applied. Iteration 4 throws `cinema.regen|iteration-budget-exhausted`.

## Acceptance criteria

1. **`AudienceTwinPredictor` (pure-static)** — Ns `cinema.audience.twin`, schema `cinema.audience.twin.v1`. Input: signed `UpcPerformancePlanReceipt` + `EnsEmotionalTensor` trajectory. Output: signed `PredictedRasaCurve` (sealed record carrying 8-rasa-axis predictions per beat + counterfactual axis + privacy-budget axis).
2. **`RegenLoop` (pure-static, bounded)** — given ValidationService's signed verdict + Twin's predicted curve, deterministically computes a **plan-level delta** (sealed record describing which beats to perturb, by how much). Emits signed `RegenIterationReceipt`. Maximum 3 iterations. Iteration counter carried in cross-iteration hash.
3. **Five-CIL-constraint witness** — every output of Audience Twin AND every RegenIterationReceipt carries:
   - `IsProposalOnly = true` (never overrides determinism)
   - `SeedReplayableCacheKey` (seed, modelVersion.weightsHash, inputCanonicalHashBlake2b)
   - Reason-trace `cinema.cog.audience.twin.<axis>` + counterfactual
   - `PrivacyBudgetEpsilonRemaining` (frozen → NaN + reason)
   - `ProvenanceClaimHash`
4. **Lock gate `PhaseEAudienceTwinLockGate`** — env `RUN_PHASE_E_AUDIENCE_TWIN_LOCK=1`, ≥ 12 falsifying tests covering schema/Ns/5-constraint witnesses/byte-identical replay/tamper-refusal/regen-iteration-budget exhausted.
5. **No-LLM witness** — architectural test asserts neither `AudienceTwinPredictor` nor `RegenLoop` reference any LLM SDK or external HTTP client.

## Gate

- Charter test suite green.
- Lock gate 12+/0/0 green.
- Stream 8 advances from ~25 % to ~75 % (NoIllusion + Twin + Regen all locked; only deployment integration remains).

## Phase ordering

Runs in Phase E. Does NOT block POC 30-sec (POC can ship without reflective regen). Does block Film#1 final-deploy: claim "the OS reflects on itself" cannot be made until this lands.
