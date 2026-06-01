# TASK — Stream 9 · VFX & Symbolic Language

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 9](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Vfx.V1` |
| Phase | D–E |
| % complete | **0 %** (`Cvs/` scaffolding only under `SharedLibrary/CinemaOS/Cvs/`) |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- **RVI** (Runtime VFX Intelligence) — emotion → VFX activation.
- Symbolic lexicon (token vocabulary, NativityLane-aware).
- Emotion-to-VFX mapping rules.
- Contextual VFX triggers (Charter Law 1, AIM attestation #8).

## What code shows today

- `SharedLibrary/CinemaOS/Cvs/` ships records + resolver signatures (E45 RVI scaffolded only).
- No emit path to Blender compositor / Geometry-Nodes from emotion axes.
- No symbolic-lexicon enum or content-addressed dictionary.

## Acceptance criteria

- `SymbolicLexicon` is a content-addressed dictionary keyed by `(NativityLane, Symbol)`.
- `Rvi.Derive(EmotionTensor, BeatContext) → VfxActivation[]` pure-static + signed.
- `VfxActivation` resolves to Blender compositor node-graph + GN modifier deltas.
- Contextual trigger pack covers all 17 NativityLanes (minimum 3 symbols per lane).
- Reason-trace `Ns = "runtime.vfx.v1.rvi"` with counterfactual.

## Gate

- Determinism: identical inputs → identical `VfxActivation[]` canonical JSON.
- Visual gate: one symbolic shot per lane → frame Blake2b stable.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `SIL_Research/05_ENGINE_3_SYMBOLIC_VFX_LANGUAGE.md`, `SIL_Research/09_THE_THIRTEEN_CATEGORIES.md`, `_moved/src/CinemaOSResearch/ResearchOnMisUnderstanding.extracted.txt`.
