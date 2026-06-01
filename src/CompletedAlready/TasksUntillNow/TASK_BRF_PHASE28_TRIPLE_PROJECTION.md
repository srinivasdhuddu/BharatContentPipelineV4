# TASK — BRF Phase 28 · Triple Projection (BE-19)

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §"Phase 28" |
| Created | 2026-05-23 night (V6n audit) — was a gap in TASK roster |
| Phase | **BRF-28** — post-Film#1 (held until BRF Phases 25-27 + Film#1 ship) |
| % complete | **0 %** — not started |
| Trigger phrase | *to be set by brother before execution* |
| Env flag | `RUN_BRF_PHASE28_LOCK=1` |

## Goal

One signed `BrfState` projects into **three** runtime channels through three
signed projection matrices, with zero re-render cost. The Audience-Body
projection is the channel that delivers brother's stated metric *"beauty
and attraction of audience"*.

## Inviolable contracts (inherited from BRF lock plan §2)

1. Behind determinism. BRF is a *scorer / proposer / projector*, never a
   renderer.
2. Zero new engine axes. Reuses Emotion / Field / CharacterPressure /
   Reflect / SelfCert.
3. No live audience telemetry. Audience-Body uses compile-time Audience
   Twin only (BE-14 prerequisite).
4. PCDU sibling-node identity: same `(AnchorHash, BrfStateHash, Seed,
   KernelTraceId)` → same PCDU node.

## Primitives

- `sealed record BrfProjectionMatrix` — 9×9 closed-form deterministic
  matrix, three variants:
  - **`CharacterMirror`** — `M_mirror(soul_id, resonance_state_hash)`;
    saturated form is Antaranga.
  - **`AntagonistPressure`** — `M_pressure(antagonist_soul_id)`; biases
    space to oppose the antagonist's grammar.
  - **`AudienceBody`** — `M_audience(audienceDial, culturalLane,
    livedState)`; modulates shot-pace × silence-density × low-freq bed
    to act on viewer physiology.
- `sealed record BrfProjection` — `Apply(brfState, projectionMatrix) →
  projectedBrf`. Pure-static, deterministic.
- Extend `PerObserverFrame` (from Phase 24) with one `BrfProjection` per
  observer + one for Audience-Body.
- `Ns = "cinema.world.brf.projection"`.

## Definition of Done

Three projections from one `BrfState` produce three distinct, signed,
reason-traced outputs that downstream consumers (RARG hints, Acoustic
Runtime, ETS) honour. Audience-Body coupling to BE-17 `LivedState` verified.

## Falsifying gates (G-PHASE28-1..4)

1. **G-PHASE28-1** — Replay determinism for each projection.
2. **G-PHASE28-2** — Three projections from same `BrfState` are pairwise
   distinct on ≥ 4 of 9 layers (showing projections are real, not aliases).
3. **G-PHASE28-3** — Antaranga unification — `M_mirror` at saturation 1.0
   applied to a fixture anchor produces byte-identical output to a
   hypothetical hand-authored Antaranga record given same
   `resonance_state_hash`. If they diverge, the unification is a lie.
4. **G-PHASE28-4** — Audience-Body projection at fixed `livedState`
   produces measurable shot-pace / silence-density / low-freq deltas vs
   neutral baseline.

## Dependencies

- BRF Phase 27 (`BrfState` + `BrfKernel`) — must ship first.
- BE-14 Audience Twin — must ship first.
- BE-17 `LivedState` — must ship first.

## Phase ordering

Held until Film#1 ships. Trigger to be set by brother. Charter Rule 1 binding.
