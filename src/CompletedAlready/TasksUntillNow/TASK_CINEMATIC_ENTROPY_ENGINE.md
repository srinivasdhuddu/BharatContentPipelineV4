# Task A32 — BE-14 Cinematic Entropy Engine (CEE) (L3)

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). Phase 21 of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/AResearch.txt` §3 + refined §4.
> **Status:** 0% — locked, awaiting brother trigger phrase **and** the inevitability-threshold manifest.
> **Honesty:** "Inevitability" is bounded by brother's signed threshold table. The engine does not invent dramatic outcomes; it crosses thresholds brother declared.

## 1. Goal

Narrative beats **precipitate from accumulated tension** when signed thresholds cross — replacing pure hand-authored beat ordering with a deterministic attractor field over PCDU history. Sits between NIK and AAD/NES.

## 2. Primitives

```
sealed record TensionAccumulator(
    string RegionId,                    // civilization region / locus
    double SuppressedTruth,             // 0..1
    double UnresolvedContradiction,     // 0..1
    double EmotionalDebt,               // 0..1
    long Timestamp_Logical,
    string Seed, string KernelTraceId, string SigBlake2B256);

sealed record ContradictionEdge(string MythicAtomA, string MythicAtomB, double Weight);

sealed record InevitabilityThreshold(
    string ArchetypeId,                 // "riot" | "silence" | "migration" | "storm" | "score-fracture"
    double TensionCutoff,
    string BrotherSigBlake2B256);

sealed record InevitableBeatProposal(
    string ArchetypeId, string RegionId,
    double TensionAtTrigger, long Timestamp_Logical,
    string Seed, string KernelTraceId, string SigBlake2B256);

static class CeeStepper
{
    private const string Ns = "VL.meta.cee";
    public static (TensionAccumulator[] next, InevitableBeatProposal[] fired)
        Step(TensionAccumulator[] prev, SceneEvent[] events,
             IReadOnlyList<ContradictionEdge> edges,
             IReadOnlyList<InevitabilityThreshold> thresholds) { /* deterministic */ }
}

// Internal Audience Twin — compile-time only, no live telemetry
static class InternalAudienceTwin
{
    private const string Ns = "VL.meta.cee.twin";
    public static AudienceTwinScore Predict(SceneBundle b, LivedState ls) { /* closed-form */ }
}
```

## 3. Brother-locked canon slot

`src/MyBrotherMemory/cee-v0/inevitability-thresholds.json` — brother signs per-archetype cutoffs. Until signed, CeeStepper refuses to emit proposals.

## 4. Definition of Done

- Deterministic over `(seed, events, edges, thresholds)`.
- NES integrates `InevitableBeatProposal` as a normal `BeatProposal`.
- Audience Twin output signed and reason-traced.
- **Grep gate:** zero live-telemetry call sites in the twin module.

## 5. Falsifying gates (`RUN_CEE_LOCK=1`)

- **G-CEE1** Replay determinism over 1000 reruns of a 40-scene fixture.
- **G-CEE2** Threshold crossing fires exact archetypal beat, reason-traced.
- **G-CEE3** Tension below threshold → no inevitable beat (no false positives).
- **G-CEE4** Audience Twin is compile-time only — grep over the repo finds zero live-signal ingress.

## 6. Charter compliance

Sealed records, primary-ctors only. Pure-static `CeeStepper` + `InternalAudienceTwin`. SeedService. `Ns = "VL.meta.cee"`. Brother-signed thresholds; tamper → refusal.

## 7. Dependencies / coupling

- Inputs: PCDU history, `MythicAtom` graph, ECPE residue, `LivedState`.
- Outputs: `InevitableBeatProposal[]` to NES (E43).
- Sibling: BE-13 MSE symbol activations can contribute to tension via configured edges.

## 8. Honest non-claim

CEE does not *predict the audience*. The internal Audience Twin is a compile-time model brother locks; it never observes a real viewer. No "engagement optimisation", no "manipulation vector". The twin exists only to give CEE a deterministic counterfactual against which to evaluate tension thresholds.
