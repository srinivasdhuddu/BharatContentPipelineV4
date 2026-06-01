# Task A33 — BE-15 Temporal Subjectivity Runtime (TSR) (L4)

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). Phase 22 of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/AResearch.txt` §6.
> **Status:** 0% — locked, awaiting brother trigger phrase **and** the time-curve reference manifest.
> **Honesty:** TSR delivers per-character POV time-warp render hints. It does not change scene duration in the cut; it changes the perceptual envelope per character POV.

## 1. Goal

Different characters experience different time densities in the same scene. TSR compiles a per-character `SubjectiveTimeCurve` and emits per-character cut-tempo / motion-blur / shutter-angle / sound-stretch hints that RARG honours as tier-independent.

## 2. Primitives

```
sealed record SubjectiveTimeCurve(
    string CharacterNodeId,
    IReadOnlyList<(double t_obj, double t_subj)> Knots,  // monotone non-decreasing
    string Seed, string KernelTraceId, string SigBlake2B256);

sealed record SubjectiveTimeline(
    string CharacterNodeId,
    IReadOnlyList<(double t_obj, double t_subj)> Sampled,
    string SigBlake2B256);

sealed record TsrRenderHints(
    string CharacterNodeId,
    double CutTempoScale, double MotionBlurScale,
    double ShutterAngleDeg, double SoundStretchScale,
    string Reason);

static class TsrCompiler
{
    private const string Ns = "VL.meta.tsr";
    public static SubjectiveTimeline Compile(
        SubjectiveTimeCurve curve, ObjectiveTimeline obj, LivedState ls,
        double rasaDominant, double attention, double identity) { /* closed-form */ }

    public static TsrRenderHints Emit(SubjectiveTimeline st) { /* closed-form */ }
}
```

The closed-form curve definition is:
`t_subj = f(t_obj, rasa, attention, identity, livedState.ExistentialTension)` — a monotonic warp parameterised by brother-locked knots.

## 3. Brother-locked canon slot

`src/MyBrotherMemory/tsr-v0/time-curves.json` — brother authors reference knots per (rasa × tension) bin.

## 4. Definition of Done

- Same `(character, objectiveTimeline, livedState, curve)` → byte-identical `SubjectiveTimeline`.
- Two characters in the same scene render with distinct measurable temporal hints (G-TSR2).
- ETS/E48 epic exposes `SubjectiveTimeCurve` as a first-class input.
- RARG honours hints at every tier (T720..T8K) deterministically.

## 5. Falsifying gates (`RUN_TSR_LOCK=1`)

- **G-TSR1** Replay determinism.
- **G-TSR2** Two-character fixture — fear character at 3s objective experiences ≥30s subjective (within configured cap); bliss character experiences ≤1s. Hints match.
- **G-TSR3** Tampered curve manifest → signed refusal.
- **G-TSR4** Counterfactual — flip `livedState.ExistentialTension` low→high → measurable subjective-time slowdown.

## 6. Charter compliance

Sealed records, primary-ctors only. Pure-static `TsrCompiler`. SeedService. `Ns = "VL.meta.tsr"`. Brother-signed curve manifest; tamper → refusal. No learned weights.

## 7. Dependencies / coupling

- Consumes: `LivedState` (BE-17), AAD `TasteVector.RasaDominanceWeights`, E37 attention.
- Emits to: RARG (per-character render-hint channel).
- Extends: ETS / E48 epic.

## 8. Honest non-claim

TSR does not slow or speed *clock time*. It bends the *perceptual envelope* per POV. A scene that is 3 seconds objective remains 3 seconds in the cut; only motion blur, sound stretch, and (for POV shots) cut tempo differ. The closed-form curves are bounded by brother-signed caps — no run-away time dilation.
