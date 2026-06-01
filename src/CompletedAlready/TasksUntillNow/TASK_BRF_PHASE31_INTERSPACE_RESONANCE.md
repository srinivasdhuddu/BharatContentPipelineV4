# TASK — BRF Phase 31 · Inter-Space Resonance + Geodesic Generator (BE-22)

| Field | Value |
|---|---|
| Source | [`../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md) §"Phase 31" |
| Created | 2026-05-23 night (V6n audit) — was a gap in TASK roster |
| Phase | **BRF-31** — post-Film#1 (held until BRF 30 ships) |
| % complete | **0 %** — not started |
| Trigger phrase | *to be set by brother* |
| Env flag | `RUN_BRF_PHASE31_LOCK=1` |

## Goal

Two BRF points across a film can share **signed resonance callbacks**.
The viewer cannot consciously detect the link; the Audience Twin can;
Beauty lifts. This is the hidden coherence audiences feel but cannot
name — what separates "a sequence of scenes" from "a film that hangs
together".

## Primitives

- `sealed record BrfResonanceLink(SourceAnchorRef, TargetAnchorRef,
  BleedChannels: { LightTemperatureGhost, ReverbTailEcho,
  SharedCostumeColor, MotifFragment }, IntensityCurve, Signature)`.
- `GeodesicGenerator` pure-static — `Path(startAnchor, endAnchor,
  genrePolicy, seed) → GeodesicStep[]`. Each step is a signed sibling
  node in PCDU; no hand-authored "transit lokas" needed.
- SIL extension techniques `ext.symbolic_motif_unfold` and
  `ext.world_breath` consume `GeodesicStep[]`.
- `Ns = "cinema.world.brf.resonance"` / `"cinema.world.brf.geodesic"`.

## Definition of Done

Geodesic determinism verified; resonance links produce measurable
cross-frame coupling; Audience Twin detects the lift even when human
viewers cannot name it.

## Falsifying gates (G-PHASE31-1..4)

1. **G-PHASE31-1** — Geodesic-Determinism — same `(start, end,
   genrePolicyHash, seed, kernelVersion)` → byte-identical step sequence.
2. **G-PHASE31-2** — Resonance-Audibility (Phase 32 cohort gate): A/B
   blind test of echo-removed vs full-resonance cut: ≥ 70 % audience
   preference for full-resonance, even though < 20 % can name the
   reason. If they can't tell unconsciously, the resonance is decorative.
3. **G-PHASE31-3** — Tampered resonance link → signed refusal.
4. **G-PHASE31-4** — Counterfactual — break a link mid-film →
   measurable Beauty drop at the affected frames.

## Dependencies

- BRF Phase 30 — Beauty Scalar must ship first (Beauty drop measurement
  depends on Beauty Scalar).
- [`TASK_GENRE_POLICIES.md`](./TASK_GENRE_POLICIES.md) — `genrePolicyHash`
  input requires the 12 brother-signed policies.

## Phase ordering

Held until Film#1 ships. Trigger to be set by brother.
