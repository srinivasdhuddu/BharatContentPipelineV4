# Task A31 — BE-13 Mythic Symbol Engine (MSE) (L2)

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). Phase 20 of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/AResearch.txt` §5 + `BResearch.txt` (Archetypal Tensors).
> **Status:** 0% — locked, awaiting brother trigger phrase **and** the canon manifest.
> **Honesty:** Symbols as executable operators only matter to the extent brother authors the operator table. Until brother signs `symbol-operators.json`, MSE ships as `Status: stub — awaiting brother canon`.

## 1. Goal

Symbols (Lotus, RiverCrossing, Eclipse, LampFlame, etc.) become **executable causal operators** with declared, bounded effects on lighting / palette / frame-rhythm / viseme / emotion-channel — replacing the mood-board-reference approach with deterministic, signed biasers of AAD `TasteVector`.

## 2. Primitives

```
enum SymbolId {
    Lotus, RiverCrossing, BrokenWheel, Eclipse, LampFlame, PeacockFeather,
    Conch, Banyan, Crown, Mask, Sword, Mirror, Door, Throne, Ocean, Bridge
} // initial 16, brother-extensible

sealed record SymbolFieldEffect(
    string Target,          // "LightingMotif" | "PaletteSkew" | "FrameRhythmBias" | "VisemeRestraint" | "EmotionGridChannel"
    double LowerBound, double UpperBound,
    double NominalBias);

sealed record SymbolOperator(
    SymbolId Id,
    IReadOnlyList<SymbolFieldEffect> FieldEffects,
    string BrotherSigBlake2B256);

sealed record SymbolContext(
    IReadOnlyList<(SymbolId Id, double Intensity)> Active,
    long Timestamp_Logical,
    string Seed, string KernelTraceId);

static class MseEvaluator
{
    private const string Ns = "VL.meta.mse";
    public static TasteVector Apply(SymbolContext ctx, TasteVector tasteIn,
        IReadOnlyDictionary<SymbolId, SymbolOperator> manifest) { /* deterministic */ }
}
```

## 3. Brother-locked canon slot

`src/MyBrotherMemory/mse-v0/symbol-operators.json` — brother authors the operator table; each entry signed with brother key. Until signed, MseEvaluator refuses to load (signed refusal, reason-traced).

## 4. Definition of Done

- Same `(symbolContext, taste, manifest)` → byte-identical biased `TasteVector`.
- Manifest signature verified at load.
- AAD pipeline consumes `MseEvaluator` output (wired as a `TasteVector` post-processor).

## 5. Falsifying gates (`RUN_MSE_LOCK=1`)

- **G-MSE1** Replay determinism over 1000 reruns.
- **G-MSE2** Tamper manifest → signed refusal on load.
- **G-MSE3** Counterfactual — invoke `Lotus` vs `BrokenWheel` on same scene → distinct `TasteVector` outputs, distinct rendered palette/pacing.
- **G-MSE4** Invoking a `SymbolId` outside the manifest → signed refusal.

## 6. Charter compliance

Sealed records, primary-ctors only. Pure-static `MseEvaluator`. SeedService. `Ns = "VL.meta.mse"` on every Reason. Manifest fixture uses textbook RSA triple `D=2753 E=17 N=3233`.

## 7. Dependencies / coupling

- Upstream of AAD (post-processes `TasteVector`).
- Consumed by BE-14 CEE (symbol activation can contribute to tension).
- Brother-locked manifest is the gating dependency.

## 8. Honest non-claim

MSE does not *interpret* symbols. It applies declared bounded biases. Whether `Lotus` *means* purity is a brother-canon question, not a system question. The system only enforces that whatever brother declared is applied deterministically and signed.
