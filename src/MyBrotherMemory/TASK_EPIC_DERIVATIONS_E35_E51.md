# TASK_EPIC_DERIVATIONS_E35_E51 — Cinematic Engine Math (14 Epics)

> **Closes AIM gap V4-G1.** Spec source: [`BharatCinemaOSAIM/04_EPICS.md`](../../BharatCinemaOSAIM/04_EPICS.md) §5 — *"For E35, E36, E37, E38, E39, E41, E42, E43, E44, E45, E46, E49, E50, E51 — the codebase contains 2-3 files each holding contracts, not implementations. The cinematic engine itself is the work of phases C through F."*

## Why this exists

`STREAM_03..09` own runtimes; no task owned the **per-epic derivation math** that turns ENS pressure-field into wind speed, attention into camera framing, character pressure into pose deltas. This is the cinematic intelligence layer.

## Scope (14 epics, each gets a sealed pure-static `Derive(...)`)

| Epic | Name | Derivation surface |
|---|---|---|
| E35 | CMS | Camera Motion Synthesis — ENS → `CameraMotionPlan` |
| E36 | EFS | Environment Field Synthesis — ENS → `EnvironmentFieldDelta` |
| E37 | DCA | Dynamic Cinematic Attention — ENS+characters → `AttentionVector` (read by E35 + E37 camera sibling) |
| E38 | EPC | Emotional Performance Compiler — ENS → `PerformancePlan` deltas |
| E39 | CMR | Cultural Music Reactor — ENS+nativity → `MusicCueProposal` |
| E41 | SVE | Symbolic VFX Engine — ENS → `SymbolicVfxTrack` |
| E42 | AFT | Acoustic Field Tensor — ENS → `AcousticFieldDelta` |
| E43 | NES | Narrative Evolution System — pressure-field → `BeatProposal[]` (LLM consumes; never authors) |
| E44 | RPR | Reflective Pose Refinement — `PerformancePlan` + reflection → adjusted poses |
| E45 | LHC | Long-Horizon Continuity — cross-scene state → `ContinuityClaim` |
| E46 | ETS | Emotional Time System — ENS → `TimeDilationCurve` (consumed by Blender frame-duration modulation) |
| E49 | CCG | Cultural Continuity Governor — per-nativity drift gate |
| E50 | ACS | Adaptive Cinematic Sensitivity — privacy-budget aware policy modulation |
| E51 | CRC | Cinematic Reflection Cycle — closed-loop scoring of every emission |

## Definition of Done

Each epic ships:

1. One sealed primary-constructor record output type.
2. One pure-static `Derive` (or `Propose`) method, no side effects.
3. `private const string Ns = "cinema.<runtime>.<epic_short>";` echoed in every `Reason` string of the output. (Reconciled 2026-05-28 Tier 1.1 — shipped code uses `cinema.cms.rigcurve`, `cinema.dca.attention`, `cinema.esp.bgm` etc. The earlier `VL.<runtime>.<epic_short>` draft is superseded; Cinema-runtime convention is `cinema.<runtime>.<axis>`. `VL.cog.*` remains reserved for VideoLab cognitive kernels.)
4. Determinism: `Derive(input1) == Derive(input1)` always, no clock/network/PID/host reads.
5. Reason-trace ≥ 3 entries per output; counterfactual_summary non-empty.
6. RSA-signed (canonical-JSON → Blake2b-256 → RSA sign with fixture `D=2753 E=17 N=3233`).
7. Cached behind seed-replayable cache (key = blake2b256(seed ‖ input_canonical_hash ‖ epic_version)).
8. Unit tests with charter filter `FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService`.

## Falsifying gates

- **G-E1:** Same input + same seed → byte-identical output across machines and runs.
- **G-E2:** Tamper any input byte → signature verification fails.
- **G-E3:** Reason-trace count ≥ 3 enforced by record invariant.
- **G-E4:** Privacy-budget frozen-scope → `NaN + frozen reason` for ACS/CRC (per [TASK_PRIVACY_BUDGET_INTEGRATION.md](./TASK_PRIVACY_BUDGET_INTEGRATION.md)).

## Dependencies

- [TASK_STREAM_01_DATA_SUBSTRATE.md](./TASK_STREAM_01_DATA_SUBSTRATE.md) (Cinema.V1 enums)
- [TASK_STREAM_02_UPC.md](./TASK_STREAM_02_UPC.md) (UPC.Compile signature graph)
- [TASK_PRIVACY_BUDGET_INTEGRATION.md](./TASK_PRIVACY_BUDGET_INTEGRATION.md) (for E50/E51)
- [TASK_NOILLUSION_AUDITOR.md](./TASK_NOILLUSION_AUDITOR.md) (for E38 attestations)

## Phase

C through F per [`09_ROADMAP.md`](../../BharatCinemaOSAIM/09_ROADMAP.md). Trigger phrase: `brother proceed epic derivations`.

## Honesty marker

These 14 derivations ARE the "turn substrate into cinema" promise of [`08_HONEST_STATE.md`](../../BharatCinemaOSAIM/08_HONEST_STATE.md) §7. Status until shipped: **not started**. Do not inflate to "scaffolded" — contracts exist, the math does not.
