# Task A38 — BRF Phase 27 · BRF Core Substance (`BrfState` + `BrfKernel`) — **BE-18**

> **Scope.** Chetana-Kshetra / BRF layer. **Phase 27** of [`BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md). Third task of the BRF range; the **first task that ships .NET code**. Phases 25–26 are manifests + AIM edits; Phase 27 is the field-substance itself.
> **Status:** 0 % — locked. Depends on Phases 25 (A36) + 26 (A37). Awaiting Phase-27 trigger.
> **Honesty (Law 18):** `BrfState` does not constitute consciousness, qualia, or phenomenology. It is **a signed nine-layer behavioral-grammar record per scene** that other kernels read. The richness of its outputs depends entirely on the richness of brother's anchors + archetypes + skins; an unsigned canon ⇒ kernel returns `frozen.no-anchors` sentinel and refuses to derive.

## 1. Why this exists

Phases 25 + 26 give the manifold its **geography** (points + substrates). Phase 27 gives it its **field-substance**: what actually fills a point at a given scene. The substitution is *"scene = location"* → *"scene = signed 9-layer field-state."* Every subsequent BRF phase (28 projections, 29 activation, 30 beauty, 31 resonance) reads `BrfState`. This is the **single shared input** to the second half of the BRF range.

## 2. Primitives (sealed record, primary ctor)

```csharp
sealed record BrfState(
    RasaVector              EmotionalBias,         // 9-D, ‖·‖₁ = 1.0
    TemporalBiasMode        TemporalBias,          // Slow | Normal | Fractured | Accelerated | Suspended
    double                  SymbolicDensity,       // 0..1
    CameraGrammarProfile    CameraGrammar,         // Handheld | Stillness | WideReverence | RapidCut | ImpossiblePov
    AcousticPhysicsProfile  AcousticPhysics,       // reverb_tail_ms, silence_density, low_freq_bed_hz, compression_ratio
    NarrativePressureMode   NarrativePressure,    // Conflict | Reflection | Revelation | Pursuit | Repose
    double                  MythicPotential,       // 0..1 (0 = mundane, 1 = archetypal)
    ConsciousnessMode       ConsciousnessBehavior, // Introspective | Outward | Chaotic | Dissolving | Coherent
    double                  DestinyWeight,         // 0..1 (0 = casual, 1 = inevitable)
    string                  AnchorRef,             // LokaAnchorId
    string                  Seed,
    string                  KernelTraceId,
    ReasonTrace             ReasonTrace,
    string                  CanonicalHashBlake2b,
    string                  SignatureRsa);
```

All five enums are closed. All four doubles are bounded `[0,1]`. No free-form strings inside the field-substance — every layer is enumerable or numerically gateable.

## 3. Kernel (pure-static, closed-form)

```csharp
static class BrfKernel
{
    private const string Ns = "cinema.world.brf.core";

    public static BrfState Derive(
        LokaAnchor                anchor,           // Phase 25
        SceneEvent                ev,               // existing
        EcpeField                 ecpeField,        // BE-12, Phase 19
        EnsSnapshot               ensSnapshot,      // existing ENS
        TerrainArchetype          archetype,        // Phase 26
        SurfaceSkin               skin,             // Phase 26
        string                    seed,
        string                    kernelTraceId)
    { /* closed-form, deterministic, no LLM, no learned model */ }

    public static BrfStep Step(
        BrfState                  prev,
        SceneEvent                ev,
        EcpeField                 ecpeField,
        EnsSnapshot               ensSnapshot,
        string                    seed,
        string                    kernelTraceId)
    { /* mutation step appended to PCR WorldStateLedger */ }
}

sealed record BrfStep(
    string     PrevBrfStateHash,
    string     NextBrfStateHash,
    BrfState   Next,
    string     SignatureRsa);
```

Closed-form means: every layer's value is a deterministic function of `(anchor, ev, ecpeField, ensSnapshot, archetype, skin, seed)`. No randomness outside `SeedService`. No model weights. No LLM. Reason-trace records **which input drove which layer** — auditable.

## 4. Cross-cutting wiring

| Consumer | What it reads |
|----------|---------------|
| Phase 28 `BrfProjection.Apply` | The entire `BrfState`; produces three projected states (Mirror / Pressure / AudienceBody). |
| Phase 29 `BrfActivationKernel` | `EmotionalBias` magnitude + `NarrativePressure` + `MythicPotential` to choose Ordinary / Liminal / Archetypal. |
| Phase 30 `BeautyKernel` | Reads `EmotionalBias` (drives `H_f`), `CameraGrammar` (`H_v`), `AcousticPhysics` (`H_a`), `TemporalBias` (`H_t`). |
| Phase 31 `GeodesicGenerator` | Walks `BrfState` deltas as edge weights; cheaper deltas preferred. |
| RARG (BE-1) | `CameraGrammar` hints sample density. |
| BSE (BE-10) | `AcousticPhysics` parameters consumed by waveguide score engine. |
| CCL (BE-11) | Existing 6-axis CCL gains Phase-30 Beauty-Fidelity axis; CCL reads `BrfState` for Felt-Fidelity input. |
| PCR `WorldStateLedger` | One `BrfStep` per scene mutation, signed sibling node in PCDU. |

Every cross-component call carries `JobId + StageId + Seed + KernelTraceId` per Charter Law 4.

## 5. Brother-locked canon slot

`src/MyBrotherMemory/brf-derivation-v0/derivation-weights.json` — the **field-weight table** that maps `(anchor.rasaDominance × ecpeField × ensSnapshot)` → each of the 9 `BrfState` layers. Schema:

```jsonc
{
  "schema": "brf-derivation-v0",
  "kernelVersion": "0.1.0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "layerWeights": {
    "emotionalBias":      { "anchorWeight": 0.50, "ecpeWeight": 0.35, "ensWeight": 0.15 },
    "temporalBias":       { "anchorWeight": 0.30, "ecpeWeight": 0.20, "ensWeight": 0.50 },
    "symbolicDensity":    { "anchorWeight": 0.45, "ecpeWeight": 0.30, "skinWeight": 0.25 },
    "cameraGrammar":      { "anchorWeight": 0.40, "narrativeWeight": 0.40, "ecpeWeight": 0.20 },
    "acousticPhysics":    { "anchorWeight": 0.35, "archetypeWeight": 0.45, "ecpeWeight": 0.20 },
    "narrativePressure":  { "anchorWeight": 0.20, "ensWeight": 0.60, "ecpeWeight": 0.20 },
    "mythicPotential":    { "anchorWeight": 0.55, "ecpeWeight": 0.25, "skinWeight": 0.20 },
    "consciousnessBehavior": { "anchorWeight": 0.40, "ecpeWeight": 0.40, "ensWeight": 0.20 },
    "destinyWeight":      { "anchorWeight": 0.25, "ensWeight": 0.65, "ecpeWeight": 0.10 }
  },
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

Weights are brother's authorship. Kernel never invents them. Unsigned ⇒ kernel returns `BrfState` with all numeric layers = `double.NaN` and reason `cinema.world.brf.core.frozen.no-weights`; downstream phases refuse to consume NaN state.

## 6. Definition of Done

- `BrfState` sealed record + 5 enums + 2 supporting profile records compile clean.
- `BrfKernel.Derive` deterministic over 1000 reruns: byte-identical `BrfState` hash.
- `BrfStep` appended to PCR `WorldStateLedger` per scene; sibling node in PCDU.
- `derivation-weights.json` brother-signed; tamper → refusal.
- Reason-trace records which input (anchor / ecpe / ens / skin) drove each layer.
- `EmotionalBias` always L1-normalizes to 1.0 ± 1e-6 post-derive.
- All 4 bounded doubles always in `[0,1]` post-derive (clamp + log if input would push outside).
- Phase-27 Playwright fixture green under `RUN_BRF_PHASE27_LOCK=1`.

## 7. Falsifying gates (`RUN_BRF_PHASE27_LOCK=1`)

- **G-PHASE27-1** Replay determinism — 1000 reruns, byte-identical `BrfState` hash for same `(anchor, ev, ecpe, ens, archetype, skin, seed, kernelVersion)`.
- **G-PHASE27-2** Tamper `BrfState` payload → load refusal signed `cinema.world.brf.core.tamper-refusal`.
- **G-PHASE27-3** Counterfactual — flip `EmotionalBias` to opposite rasa (e.g. `shringara → bhibhatsa`) → measurable drift on ≥ 4 of the other 8 layers. If layers are independent, the field-substance claim is fake.
- **G-PHASE27-4** Grep gate — no LLM call sites anywhere in `BrfKernel.cs`. (Matches: `OpenAi|Claude|Llama|Ollama|gpt|llm` ⇒ build fail.)
- **G-PHASE27-5** Grep gate — no learned model imports (`onnx|torch|tensorflow`) in `BrfKernel.cs`.
- **G-PHASE27-6** Unsigned `derivation-weights.json` ⇒ all numeric layers are NaN and reason is `frozen.no-weights`. Downstream consumers in Phases 28–32 must refuse NaN state.
- **G-PHASE27-7** L1 normalization of `EmotionalBias` post-derive: tolerance 1e-6.
- **G-PHASE27-8** Bounded-double clamp: derived `SymbolicDensity / MythicPotential / DestinyWeight` always in `[0,1]`; out-of-range inputs are logged and clamped, never silently truncated.

## 8. Charter compliance

Sealed record, primary-ctor only. Pure-static `BrfKernel`. SeedService for any internal randomness (currently none — derivation is closed-form deterministic). `Ns = "cinema.world.brf.core"` echoed in every reason. Signed canonical-JSON manifests. Fixed UTC `2026-05-04T12:00:00Z` in fixtures. Law A12: no LLM as decision-maker — `BrfKernel` is the brain; LLMs (if any in narration) read its output, never write it. Law 18: NaN sentinel under unsigned canon, never paraphrased into fake values.

## 9. Honest level model

This phase claims:
> *A signed, deterministic, closed-form record of nine behavioral-grammar layers per scene, driven by brother-signed weights over anchor + ecpe + ens + substrate inputs, that all downstream BRF kernels read instead of re-deriving from scratch.*

It does **not** claim sentience, lived experience (that is BE-17 / Phase 24, already locked in [`TASK_LIVED_STATE_OBSERVER_CORE.md`](./TASK_LIVED_STATE_OBSERVER_CORE.md)), or that any frame is beautiful (that is Phase 30). It is a **substrate-of-state**, nothing more, nothing less.

## 10. Dependencies / coupling

- Consumes: Phase 25 (A36) `LokaAnchor`; Phase 26 (A37) `TerrainArchetype` + `SurfaceSkin`; existing `EcpeField` (BE-12, A30); existing `EnsSnapshot`; engine axes ([`EmotionAxis.cs`](../CinemaOS/Eci/EmotionAxis.cs), [`FieldAxis.cs`](../CinemaOS/Field/FieldAxis.cs), [`CharacterPressureAxis.cs`](../CinemaOS/Cpf/CharacterPressureAxis.cs)).
- Consumed by: Phases 28 (projections), 29 (activation), 30 (beauty), 31 (resonance), 32 (Film#1 gate). Also: RARG (BE-1), BSE (BE-10), CCL (BE-11), LivedState (BE-17, optional coupling).
- Brother-canon slot: `brf-derivation-v0/derivation-weights.json` — gating; unsigned ⇒ NaN sentinel.
- Privacy / observer integration: `BrfState` is **scene-keyed, not observer-keyed**. Per-observer interpretation happens in Phase 28 projections, not here.
