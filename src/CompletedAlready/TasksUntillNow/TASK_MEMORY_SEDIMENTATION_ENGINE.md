# Task A34 — BE-16 Memory Sedimentation Engine (MemSed) (L5)

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). Phase 23 of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/BResearch.txt` (Semantic Mass) + `CResearch.txt` (existential strata).
> **Status:** 0% — locked, awaiting brother trigger phrase **and** the sediment-curve manifest.
> **Honesty:** PCDU extension only. The strata are a deterministic geological model; they are not autobiographical memory.

## 1. Goal

Places and objects accumulate **signed geological strata**: memory layers, trauma fossils (non-decaying), mythic sediment (recurrence-amplified). A temple that hosted betrayal in scene 7 renders measurably differently in scene 57 — and the receipt proves why.

## 2. Primitives

```
sealed record MemoryStratum(
    string LocationNodeId_or_ObjectNodeId,
    int Layer,
    string[] EventHashes,
    ColorTripletEmotion EmotionalDeposit,
    double DecayCoefficient,            // 0..1 per logical-time tick
    double SedimentationDepth,          // monotone-increasing
    long Timestamp_Logical,
    string Seed, string KernelTraceId, string SigBlake2B256);

sealed record TraumaFossil(             // never decays below floor
    string NodeId, ColorTripletEmotion Deposit, double Floor, string Sig);

sealed record MythicSediment(           // amplifies on re-invocation
    string NodeId, string MythicAtomId, int InvocationCount,
    double AmplificationCurve, string Sig);

sealed record StratumStack(IReadOnlyList<MemoryStratum> Strata,
                          IReadOnlyList<TraumaFossil> Fossils,
                          IReadOnlyList<MythicSediment> Sediment);

static class MsEngSedimenter
{
    private const string Ns = "VL.meta.memsed";
    public static PcduNode AppendStratum(PcduNode node, SceneEvent ev,
        IReadOnlyDictionary<string, double> decayCurves) { /* append-only, Merkle */ }
}

static class MsEngAccessor
{
    private const string Ns = "VL.meta.memsed.read";
    public static StratumStack Read(string nodeId, long now,
        IReadOnlyDictionary<string, double> amplificationCurves) { /* deterministic */ }
}
```

## 3. Brother-locked canon slot

`src/MyBrotherMemory/mseng-v0/sediment-curves.json` — brother signs decay & amplification curves per event class.

## 4. Definition of Done

- Append-only: Merkle chain over strata; tamper detected.
- Same temple fixture queried at scene-N+50 returns strata in stable order with stable depths.
- AAD output for a "sacred temple" location differs measurably from an identical-geometry blank-history temple; reason-trace cites the strata.

## 5. Falsifying gates (`RUN_MSENG_LOCK=1`)

- **G-MSEng1** Append-only invariant — tamper historical stratum → chain hash fails.
- **G-MSEng2** Trauma fossil never decays below its signed floor across simulated 1000 logical-time ticks.
- **G-MSEng3** Mythic sediment amplifies on re-invocation per signed amplification curve (counterfactual check).
- **G-MSEng4** AAD output for sacred-temple vs blank-temple is measurably different; reason-trace cites strata.

## 6. Charter compliance

Sealed records, primary-ctors only. Pure-static accessors. SeedService. `Ns = "VL.meta.memsed"`. Brother-signed curve manifest; tamper → refusal. PCDU append-only invariant preserved.

## 7. Dependencies / coupling

- Extends: PCDU schema (sibling claim per stratum).
- Consumed by: AAD (location-conditioned `TasteVector` bias), ECPE (seed for residue at sedimented voxels), MSE (sediment can activate symbols), `LivedState.MemoryActivation`.

## 8. Honest non-claim

MemSed is not "the world remembers". It is a signed ledger of declared events with declared decay/amplification, queried deterministically. Any felt-meaning interpretation is downstream of brother-canon (sediment curves + symbol operators + LivedState constitution).
