# TASK_AUTONOMOUS_ARTISTIC_DIRECTOR — Cinema OS as Its Own Artist

> **Brother's directive (2026-05-22):** *"BharatCinemaOS being its own artist."*
> **AIM ref:** [`10_INNOVATIONS_BEYOND_RESEARCH.md` §14](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## Why this exists

Every generative-cinema product requires a human in the loop to choose the rasa, the lens, the lighting motif, the cut tempo. That is a *tool*. An *artist* remembers prior works and decides. The AAD is the layer that decides taste **without an operator prompt**, deterministically, from PCDU history + Charter aesthetics + current beat proposals.

The AAD is **not** an LLM. It is a closed-form policy over a signed feature vector. Same seed → same taste vector → same film aesthetic. Replayable.

## Architecture

```
PCDU history (prior films)          Charter aesthetics (locked)
        \                             /
         \                           /
          ▼                         ▼
   PriorWorkFeatureVector     CharterTasteAnchor
            \                  /
             \                /
              ▼              ▼
        AutonomousArtisticDirector  (pure static, deterministic)
                     │
                     ▼
          TasteVector per scene  ──signed──▶  consumed by SIL + RARG + RAS
```

## Scope

1. `TasteVector` sealed record. Fields:
   - `RasaDominanceWeights: IReadOnlyDictionary<Rasa, double>` (9 axes, sum = 1.0)
   - `FrameRhythmBias: double` (−1.0 = languid, +1.0 = staccato)
   - `LightingMotif: LightingMotifId` (enum, ~24 motifs)
   - `PaletteSkew: ColorTriplet` (Lab-space shift)
   - `VisemeRestraint: double` (0..1, controls dialogue-track density)
   - `Seed`, `KernelTraceId`, `SigBlake2B256`

2. `PriorWorkFeatureExtractor` pure-static — walks the PCDU library, emits a fixed-length `PriorWorkFeatureVector` (signed, cached). Idempotent.

3. `CharterTasteAnchor` — a JSON file in the AIM folder declaring brother-locked aesthetic priors (e.g., "Bharatanatyam mudras over Method gestures", "warm 3500K hero lighting", "no jump-cuts under 0.8s"). Signed at build.

4. `AutonomousArtisticDirector` pure-static. Inputs: `BeatProposal[]` (from E43 NES), `PriorWorkFeatureVector`, `CharterTasteAnchor`, `Seed`. Output: `TasteVector` per scene. Computation is a fixed analytical formula, no learned weights without a signed weights manifest.

5. Consumer wiring:
   - SIL reads `TasteVector` to bias kernel parameters (attention threshold, rhythm gate).
   - RARG reads `TasteVector` to bias finalization (e.g., `PaletteSkew` applied in BPF colour management).
   - RAS reads `TasteVector` to bias sample distribution.

## Definition of Done

- All types sealed primary-constructor records / pure-static.
- `Ns = "VL.direction.aad";` echoed in every `Reason`.
- Determinism: same `(seed, PCDU history hash, BeatProposal[])` → byte-identical `TasteVector` across machines.
- Replay test: re-run AAD over Film#1 fixture → `TasteVector` matches recorded golden.
- Counterfactual fixture: swap `CharterTasteAnchor` for a degraded variant → `TasteVector.LightingMotif` differs predictably.
- AAD output is a field on the `PerformancePlan` provenance chain.

## Falsifying gates

- **G-AAD1:** Replay determinism — 1000 runs same inputs → 1 unique TasteVector hash.
- **G-AAD2:** Counterfactual sensitivity — swap one PCDU prior-film node → TasteVector hash changes; the diff is reason-traced.
- **G-AAD3:** Operator-prompt absence — under a feature flag `AAD_DISALLOW_OPERATOR_OVERRIDE=true`, no operator-supplied taste field can bypass the AAD. Any override attempt = signed refusal.
- **G-AAD4:** Charter-anchor binding — tamper `CharterTasteAnchor` → signature verification fails → AAD refuses to compute.

## Dependencies

- [TASK_PCDU_12_CLAIMS_LEDGER.md](./TASK_PCDU_12_CLAIMS_LEDGER.md) (PCDU library traversal)
- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) (E43 NES `BeatProposal[]`)
- [TASK_SIL_SCENE_INVENTION_LAYER.md](./TASK_SIL_SCENE_INVENTION_LAYER.md) (consumer)
- [TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md](./TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md) (consumer)

## Phase

E. Trigger phrase: `brother proceed autonomous director`.

## Honesty marker

Today the system has zero autonomous taste. Every aesthetic choice is operator-prompted or kernel-defaulted. Status: **not started**. Until the AAD ships, the "Cinema OS is its own artist" claim is aspiration, not fact.
