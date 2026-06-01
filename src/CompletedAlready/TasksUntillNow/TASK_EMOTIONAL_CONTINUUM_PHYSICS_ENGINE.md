# Task A30 — BE-12 Emotional Continuum Physics Engine (ECPE) (L1)

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). Phase 19 of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/AResearch.txt` §1 (Emotional Field Physics).
> **Status:** 0% — locked, awaiting brother trigger phrase.
> **Honesty:** Film#1 ships on Level 1 substrate. This is Level 4 work; the system does not "have emotions as physics" until ECPE passes its gates.

## 1. Goal

Treat emotions as **propagating scalar fields** over scene volume, with deposition (residue), decay, and accumulation (gravity wells). Replace per-character emotion parameters with a deterministic field solver in the same math family as BAL.

## 2. Primitives (sealed records, primary ctors only)

```
enum EmotionFieldId { Bhaya, Karuna, Shanta, Rudra, Vira, Hasya, Adbhuta, Bibhatsa, Shringara }

sealed record EmotionGrid(
    Vector3Int Dim,
    double VoxelSize,
    IReadOnlyDictionary<EmotionFieldId, double[]> Channels,  // length = Dim.X*Dim.Y*Dim.Z
    long Timestamp_Logical,
    string Seed, string KernelTraceId, string SigBlake2B256);

sealed record EmotionResidue(
    Vector3Int Voxel, EmotionFieldId Channel, double Intensity,
    long Timestamp_Logical, string Seed, string KernelTraceId, string SigBlake2B256);

sealed record EmotionGravityWell(
    Vector3Int Voxel, EmotionFieldId Channel,
    double AccumulatedIntensity, double InfluenceRadiusVoxels,
    string Sig);

static class EcpePropagator
{
    private const string Ns = "VL.meta.ecpe";
    public static EmotionGrid Step(EmotionGrid prev, IReadOnlyList<EmotionEvent> events, double dt) { /* FDTD */ }
}
```

## 3. Definition of Done

- Same `(seed, sceneVolume, emotionalEvents[])` → byte-identical `EmotionGrid[]` across machines (FP rounding `1e-6`).
- Residue ledger appended to PCDU (signed, Merkle-chained).
- Reason-trace `VL.meta.ecpe.{step|deposit|well}` on every output.

## 4. Falsifying gates (Playwright env `RUN_ECPE_LOCK=1`)

- **G-ECPE1** Replay determinism over 1000 reruns of a 40-scene fixture.
- **G-ECPE2** Betrayal-scene fixture deposits fear-residue at temple voxel; 5 scenes later the same temple shows traceable lighting/pacing drift toward fear-affected defaults. Reason-trace shows the residue.
- **G-ECPE3** Tampered residue ledger → signed refusal on load.
- **G-ECPE4** Counterfactual — same physical scene with vs without residue → measurable difference in AAD output `TasteVector`.

## 5. Charter compliance

Sealed records, primary-ctors only. Pure-static `EcpePropagator`. SeedService for randomness. `Ns = "VL.meta.ecpe"` echoed in every Reason. No `--force`, no `--no-verify`. Append-only PCDU. Closed-form math, no learned weights.

## 6. Dependencies / coupling

- Consumes BAL field-solver math primitives (re-use; do not fork).
- Emits to PCDU and to AAD (`TasteVector` bias) and ECPE feeds `LivedState.EmotionalInertia` (BE-17).
- Brother-locked manifest slot: none required for L1; threshold tuning lives in BE-14.

## 7. Honest non-claim

ECPE is closed-form physics — not a learned emotional model. It does not "understand" emotions; it propagates declared deposits per declared diffusion/decay constants. Any narrative power is bounded by the brother-authored emotional-event source list, not by the solver.
