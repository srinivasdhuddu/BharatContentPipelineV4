# TASK — BRF Phase 30 · Beauty Scalar and Rasa-Sangam Engine (BE-21)

> **Brother's stated #1 metric quoted verbatim from the BRF lock plan
> provenance:** *"beauty and attraction of audience is more to me"*.
> This TASK is the single engineering register that makes that metric
> a measured, signed, gateable first-class output rather than a vibe.

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §"Phase 30" |
| Created | 2026-05-23 night (V6n audit) — **was the most expensive gap in the TASK roster** |
| Phase | **BRF-30** — post-Film#1 (held until BRF 27-29 ship) |
| % complete | **0 %** — not started |
| Trigger phrase | *to be set by brother* |
| Env flag | `RUN_BRF_PHASE30_LOCK=1` |

## Goal

Beauty as a measured, signed, gateable first-class output. Closed-form,
deterministic formula. Geometric mean of four harmonics — any zero kills
beauty (correct: a film with perfect visuals but no audio is not
beautiful as cinema; same for any other harmonic at zero).

## Primitives

- `enum BeautyHarmonic { Visual, Acoustic, Temporal, Field }`.
- `sealed record BeautyFrame(H_v, H_a, H_t, H_f ∈ [0,1], Beauty_frame,
  ReasonTrace, FrameHashBlake2b, Signature)`.
- `BeautyKernel` pure-static — formula:
  - **`H_v`** = closed-form composition score (golden-ratio + color-wheel
    triad/complement + negative-space ratio).
  - **`H_a`** = silence-density × music-rasa-alignment × ambient-bed-phase.
  - **`H_t`** = cut-cadence vs ENS rasa-arc tempo (lag/lead penalized).
  - **`H_f`** = audience-emotion-channel coherence (`FieldAxis` 8-channel
    pull-alignment).
  - $\text{Beauty}_{\text{frame}} = \sqrt[4]{H_v \cdot H_a \cdot H_t \cdot H_f}$ — geometric mean.
- BE-3 RAS biases ray-sample density toward high-Beauty regions of the
  frame; T720 cost discipline preserved (see
  [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md)).
- `BeautyFrame` Blake-hash signed into the BPF tile bundle.
- `Ns = "cinema.world.brf.beauty"`.

## Definition of Done

`BeautyKernel` is pure, deterministic, signed; Film#1 fixture reports
per-frame Beauty trajectory; CCL gains a 7th axis: **Beauty-Fidelity**
(was declared average Beauty achieved?).

## Falsifying gates (G-PHASE30-1..5)

1. **G-PHASE30-1** — Replay determinism (byte-identical `BeautyFrame`
   per frame across reruns).
2. **G-PHASE30-2** — Beauty-Audience Coupling (deferred to Phase 32
   cohort study): frames in top quartile of `Beauty_frame` must show
   ≥ 30 % lower `θ_leave` than bottom quartile in a 200-viewer cohort.
   If beauty doesn't reduce departure, beauty isn't real.
3. **G-PHASE30-3** — Tamper any harmonic input → `BeautyFrame` signature
   breaks.
4. **G-PHASE30-4** — Counterfactual — kill `H_a` (mute audio) →
   `Beauty_frame = 0` (geometric mean property holds).
5. **G-PHASE30-5** — Cost gate — RAS biasing toward high-Beauty regions
   does not exceed T720 budget per `16_QUALITY_BUDGET_INNOVATION.md`.

## Dependencies

- BRF Phases 27, 28, 29 — must ship first.
- BE-3 RAS — must exist as biasing surface.

## Phase ordering

Held until Film#1 ships. Trigger to be set by brother. **Highest
brother-value engineering primitive in the entire BRF tier — keep at
top of post-Film#1 ladder.**
