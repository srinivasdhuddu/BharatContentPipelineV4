# TASK — BRF Phase 29 · Liminal Activation Threshold (BE-20)

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §"Phase 29" |
| Created | 2026-05-23 night (V6n audit) — was a gap in TASK roster |
| Phase | **BRF-29** — post-Film#1 (held until BRF 28 ships) |
| % complete | **0 %** — not started |
| Trigger phrase | *to be set by brother* |
| Env flag | `RUN_BRF_PHASE29_LOCK=1` |

## Goal

Spaces transition deliberately between **Ordinary**, **Liminal**, and
**Archetypal** registers when emotional intensity crosses signed
thresholds. This is where most beauty is born; we measure it and
protect it.

## Primitives

- `enum BrfActivationMode { Ordinary, Liminal, Archetypal }`.
- `sealed record BrfActivation(OrdinaryGrammarHash, ArchetypalGrammarHash,
  LiminalThreshold, CurrentIntensity, Mode, Signature)`.
- **`LiminalThresholdTable`** — brother-signed per-genre table:
  Devotional 0.35, Mythology 0.40, Moral 0.50, Historical 0.55,
  Biography 0.55, Educational 0.65, Romance 0.55, Comedy 0.75,
  Thriller 0.60, Adventure 0.60, Fantasy 0.55, SciFi 0.65.
  Source of truth: `src/MyBrotherMemory/brf-thresholds-v0/liminal.json`.
- `BrfActivationKernel` pure-static — `Step(brfState, intensity, threshold)
  → activation`. Closed-form.
- `Ns = "cinema.world.brf.activation"`.

## Definition of Done

Threshold crossings fire deterministically; archetypal grammar is
byte-identical given same `(anchor, soul, seed)`; tampered threshold
table refuses load.

## Falsifying gates (G-PHASE29-1..4)

1. **G-PHASE29-1** — Replay determinism over 1000 reruns of a 40-scene
   fixture with two threshold crossings.
2. **G-PHASE29-2** — Tampered `liminal.json` → signed refusal.
3. **G-PHASE29-3** — Archetypal-Lift Detectability (deferred to Phase 32
   cohort study): 60-viewer blind survey identifies the
   Liminal→Archetypal transition within ±2 seconds at χ² p<0.01 vs
   random-time baseline. If they can't feel the lift, we faked it.
4. **G-PHASE29-4** — Counterfactual — same scene at intensity below
   threshold vs above → measurable `BrfState` drift on ≥ 5 of 9 layers.

## Dependencies

- BRF Phase 28 — Triple Projection (the projections drive the intensity
  channel).

## Phase ordering

Held until Film#1 ships. Trigger to be set by brother.
