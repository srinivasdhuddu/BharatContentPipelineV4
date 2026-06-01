# Task A35 — BE-17 `LivedState` Observer Core (L6) — *Bottleneck.txt finding*

> **Scope.** Computational Metaphysics layer (Level 4, post-Film#1). **Phase 24** of [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](../../BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). Source: `AuditResearchBySreeni/Bottleneck.txt` — **master finding**.
> **Status:** 0% — locked. The deepest dependency on brother-authored canon in the entire stack.
> **Honesty (Law 18):** Without brother's *observer constitution* (`livedstate-v0/observer-constitution.json`), this entire task ships as a structurally-correct empty shell. The shape of `LivedState` does not constitute grounding; brother's philosophy of grounding does. Until then, BE-17 is *scaffolding*, not the answer.

## 1. Why this exists

The Bottleneck.txt finding (brother): meaning is *grounded* in an observer. Cinema OS as of V5b can verify *what was rendered* (CCL); it cannot answer *was this scene felt*. The missing primitive is an observer-core sealed record carried through every kernel as a new reason-trace axis. This task installs that primitive and wires it cross-cutting.

## 2. Primitive (sealed record, primary ctor)

```
sealed record LivedState(
    string ObserverId,                       // CharacterNodeId | "INTERNAL_TWIN"
    double Anticipation,                     // 0..1
    ColorTripletEmotion EmotionalInertia,    // current emotional momentum
    double SymbolicSaturation,               // 0..1 — how full of active symbols
    IReadOnlyList<MemoryStratumRef> MemoryActivation,
    double IdentityResonance,                // -1..1 — match between observer & scene
    double ExistentialTension,               // 0..1
    double TranscendenceThreshold,           // 0..1 — distance to a transcendent beat
    long Timestamp_Logical,
    string Seed, string KernelTraceId, string SigBlake2B256);
```

## 3. Advancer

```
static class LivedStateAdvancer
{
    private const string Ns = "VL.meta.livedstate";

    public static LivedState Step(
        LivedState prev,
        SceneEvent ev,
        EmotionGrid ecpeField,
        SymbolContext mseContext,
        StratumStack msengStrata,
        IReadOnlyDictionary<string, double> brotherConstitution) { /* closed-form */ }
}
```

`brotherConstitution` is the field-weight table brother authors. The Step function is closed-form deterministic — **no LLM, no learned model** (grep gate enforced).

## 4. Cross-cutting wiring (this is the load-bearing part)

| Consumer | Effect |
|----------|--------|
| AAD | `TasteVector` bends per `LivedState` (per-observer taste). |
| BSE | Score bends per observer when POV is character-coupled (E37 + LivedState). |
| TSR (BE-15) | `SubjectiveTimeCurve` depends on `LivedState.ExistentialTension`. |
| **CCL** | Gains a **6th verification axis: Felt-Fidelity** — was the scene experienced (per the observer's LivedState trajectory) consistently with the AAD intent? |

`PerObserverFrame` records one `LivedState` per scene per observer; for Film#1 + post, the observers are *named character POVs* + the *INTERNAL_TWIN* from CEE (BE-14). No real-person observer is admitted into the system pre-launch.

## 5. Brother-locked canon slot (the deepest)

`src/MyBrotherMemory/livedstate-v0/observer-constitution.json`:

- field weights per (rasa × archetype × scene-class)
- per-observer base envelopes (`Anticipation`, `IdentityResonance` priors)
- transcendence-threshold definitions (what counts as a transcendent beat in brother's canon)
- privacy-budget integration block (frozen-scope for hypothetical real-person observers)

Until signed, `LivedStateAdvancer.Step` returns a frozen sentinel and emits the reason `VL.meta.livedstate.frozen.no-constitution`. CCL reads that and refuses to evaluate Felt-Fidelity — by design.

## 6. Definition of Done

- `LivedStateAdvancer` deterministic; 1000-rerun byte-identical.
- Per-scene per-observer `LivedState` written to PCDU as a sibling claim, signed.
- CCL Felt-Fidelity axis ships and is evaluated on Film#1 fixture.
- Counterfactual: same scene with `ExistentialTension = 0.0` vs `0.9` → measurable AAD + BSE + TSR drift; CCL reports the drift as *expected*, not a failure.
- Verification report explicitly states: *"scene was felt with tension X, anticipation Y, transcendence-distance Z"* — never *"scene is rated 8.7/10"*.

## 7. Falsifying gates (`RUN_LIVEDSTATE_LOCK=1`)

- **G-LS1** Replay determinism over 1000 reruns.
- **G-LS2** Tampered `LivedState` → signed refusal on load.
- **G-LS3** Cross-observer divergence — two observers in same scene produce two distinct `LivedState` trajectories, both signed.
- **G-LS4** Felt-Fidelity drift detection — inject AAD intent Karuna but force LivedState trajectory ending in Hasya → CCL flags it.
- **G-LS5** No LLM call sites in `LivedStateAdvancer` (grep gate).
- **G-LS6** Privacy budget integration — `LivedState` of a real-person observer (post-launch hypothetical) requires frozen-scope per CIL constraint 4; if scope is frozen, fields are NaN with frozen reason.

## 8. Charter compliance

Sealed record, primary-ctor only. Pure-static `LivedStateAdvancer`. SeedService. `Ns = "VL.meta.livedstate"` echoed in every Reason. Brother-signed constitution; tamper → refusal. No learned weights. Append-only PCDU sibling.

## 9. Honest level model

This is the apex of the Computational Metaphysics layer (Level 4). It does not claim consciousness, sentience, qualia, or phenomenology. It claims:

> *"A signed, deterministic record per observer per scene of the seven measurable surrogates brother named — carried through every kernel and gated by brother-authored canon — so the system can finally answer 'was this scene felt?' instead of merely 'was this scene rendered as ordered?'."*

That is the maximum honest claim. Anything beyond is brother's philosophy of grounding, which the system enforces but does not invent.

## 10. Dependencies / coupling

- Consumes: ECPE (BE-12), MSE (BE-13), MemSed (BE-16), AAD `TasteVector`, attention.
- Consumed by: AAD, BSE, TSR (BE-15), CCL (new Felt-Fidelity axis).
- Brother-locked manifest: gating dependency for non-frozen operation.
- Privacy budget: integrated per CIL constraint 4.
