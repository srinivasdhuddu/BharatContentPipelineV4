# TASK — BRF Phase 32 · Film#1 Cross-Genre Integration Gate (BE-CLOSE)

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §"Phase 32" |
| Created | 2026-05-23 night (V6n audit) — was a gap in TASK roster |
| Phase | **BRF-32 / BE-CLOSE** — final BRF gate (held until BRF 25-31 ship + Film#1 has watchable output) |
| % complete | **0 %** — not started |
| Trigger phrase | *to be set by brother* |
| Env flag | `RUN_BRF_PHASE32_LOCK=1` |

## Goal

Prove the manifold actually serves all 12 genres without partition, and
that Beauty + Liminal + Resonance work on a real film, not a fixture.
The closing gate that authorises the BRF tier as shipped.

## Primitives

- Film#1 production pass with BRF active across all scenes.
- **Cross-Genre Reuse Ledger** — per-anchor genre-touch counter; signed.
- 200-viewer cohort study + 60-viewer blind detectability survey
  (extends [`18_FALSIFIABLE_GATES.md`](../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md)).
- Honest verdict report — Law 12 truthful: if any gate fails, state
  explicitly in the verification report.

## Definition of Done

- Σ ≤ 24 archetypes served all genres represented in Film#1.
- Cross-Genre Reuse Rate ≥ 60 % (anchors used by ≥ 2 genres).
- Beauty average ≥ 0.65 across Film#1 (gate threshold, brother-confirmable).
- All Phase 25–31 gates pass on Film#1 footage, not just fixtures.

## Falsifying gates (G-PHASE32-1..6)

1. **G-PHASE32-1** — Σ ≤ 24 across whole film.
2. **G-PHASE32-2** — Reuse Rate ≥ 60 %.
3. **G-PHASE32-3** — Beauty average ≥ 0.65; if below, this plan ships
   with a signed admission of partial victory rather than a paraphrased
   PR-ready claim.
4. **G-PHASE32-4** — θ_leave per genre stays under Contract D-2 ceilings.
5. **G-PHASE32-5** — Beauty-Fidelity CCL axis reports declared-vs-achieved
   within ± 0.05.
6. **G-PHASE32-6** — All Phase 25–31 fixture gates still green when
   re-run against Film#1 BPF bundle.

## Dependencies

- BRF Phases 25-31 — must all ship green first.
- Film#1 must have watchable output (Phase M M9+ acceptance).
- 200-viewer + 60-viewer cohort recruitment (operations, not engineering).

## Phase ordering

Held until Film#1 ships **and** BRF Phases 25-31 ship. Trigger to be set
by brother. This is the closing gate of the entire BRF tier.
