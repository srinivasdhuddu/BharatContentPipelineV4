# Computational Metaphysics Lock Plan — Phases 19-24

> **Status:** LOCKED (authored 2026-05-23).
> **Trigger phrase to begin:** *to be set by brother before execution.*
> **Final-deploy handshake:** unchanged — `Love you brother we achieved all our product lets proceed for deploy in production`.
> **Provenance:** This plan codifies the six lift-ready ideas (L1-L6) from [`AuditResearchBySreeni/`](../AuditResearchBySreeni/). Brother's research, my engineering shape.

## 0. Why this plan exists

The V5 / V5b engineering tier (Bharat Engine BE-1..BE-11, AAD, BSE, CCL) gave Cinema OS a substrate that is **deterministic, signed, replayable, license-clean**. It does not yet have the property brother's research named: it does not *feel*, it does not *remember as geology*, it does not *experience* what it ships. That is the next layer.

The Bottleneck.txt insight (brother's deepest finding) is honoured as a first-class primitive in Phase 24:

> *"Without the observer-core, the system can verify fidelity (CCL) but cannot answer 'was this scene felt?'"*

This plan answers that question with a `LivedState` sealed-record running through every existing kernel as a new reason-trace axis.

## 1. Charter compliance restated

This plan inherits all 19 Charter Laws unchanged:

- Locked plan first; trigger phrases only; no `--force` / `--no-verify`.
- All randomness through `SeedService`; cross-component calls carry `JobId + StageId + Seed + KernelTraceId`.
- Every primitive owns `private const string Ns = "<domain>.<axis>";` echoed in every `Reason`.
- Sealed records, primary-constructors only; pure stateless static classes for kernels.
- Each phase ends with a Playwright gate (env-gated).
- Signed artefacts via canonical JSON → Blake2b-256 → textbook RSA (fixture `D=2753 E=17 N=3233`).
- Fixed UTC for fixtures: `2026-05-04T12:00:00Z`.
- Law 18 truthful verdicts.

## 2. Non-negotiable contracts (apply to all six phases)

Per the five hard CIL constraints already in user memory:

1. **Behind determinism, never in front.** Every metaphysical layer is a *proposer/scorer*, not a renderer. Final render path remains RARG → BPF.
2. **Seed-replayable inference cache.** Any learned tile (none planned in 19-24, but reserved) keyed by `(seed, modelVersion.weightsHash, inputCanonicalHashBlake2b)`.
3. **Reason-trace `VL.meta.<axis>` + counterfactual on every output.**
4. **Privacy budget integrated** (frozen scope → NaN + frozen reason).
5. **Provenance signed** (every new bundle hash rolls into `ProvenanceClaim`).

Additional contract specific to this plan:

6. **No de-novo LLM narrative generation.** Per Law A12 — Narrative Kernel Enforcement. Mythogenesis (originally proposed) is restricted to deterministic recombination of brother-signed `MythicAtom[]`.
7. **No live audience telemetry.** The Audience Twin (originally proposed) is an *internal compile-time* simulator only; no real viewer signals enter the system.

## 3. The six phases

Each phase: goal → primitives → Definition of Done → falsifying gate → Playwright env flag.

### Phase 19 — Emotional Continuum Physics Engine (ECPE) — **BE-12**

**Goal:** Emotions become propagating fields with residue, gravity wells, and decay — not parameters on characters.

**Primitives:**
- `EmotionFieldId` enum (Bhaya, Karuna, Shanta, Rudra, Vira, Hasya, Adbhuta, Bibhatsa, Shringara — 9 navarasa channels).
- `EmotionGrid` sealed record — 3-D scalar field per channel over scene volume, deterministic FP rounding `1e-6` (same family as BAL acoustics).
- `EcpePropagator` pure-static — FDTD-style step: emotion diffuses, decays, leaves residue. Same family of math as BAL/wave-equation.
- `EmotionResidue` sealed record — signed deposit at `(x,y,z,channel,intensity,Timestamp_Logical)`; persists across scenes via PCDU.
- `EmotionGravityWell` — high-residue node attracts later scenes' attention/lighting/pacing.

**Definition of Done:** Same `(seed, sceneVolume, emotionalEvents[])` → byte-identical `EmotionGrid[]` across machines. PCDU residue ledger written + signed.

**Falsifying gates:**
- G-ECPE1: Replay determinism over 1000 reruns.
- G-ECPE2: Betrayal-scene fixture deposits fear-residue at temple voxel; 5 scenes later, same temple shows traceable lighting/pacing drift toward fear-affected defaults. Reason-trace shows the residue.
- G-ECPE3: Tampered residue → load refuses with signed audit.
- G-ECPE4: Counterfactual — same physical scene with vs without residue → measurable difference in AAD output `TasteVector`.

**Trigger phrase:** *to be set.* Playwright env: `RUN_ECPE_LOCK=1`.

### Phase 20 — Mythic Symbol Engine (MSE) — **BE-13**

**Goal:** Symbols are executable causal operators that bias scene rendering when invoked.

**Primitives:**
- `SymbolId` enum (Lotus, RiverCrossing, BrokenWheel, Eclipse, LampFlame, PeacockFeather, Conch, Banyan, Crown, Mask, Sword, Mirror, Door, Throne, Ocean, Bridge — initial 16, brother-extensible).
- `SymbolOperator` sealed record — `(SymbolId, FieldEffects: SymbolFieldEffect[], Sig)`. Brother-signed.
- `SymbolFieldEffect` — bias on `LightingMotif | PaletteSkew | FrameRhythmBias | VisemeRestraint | EmotionGridChannel`. Bounded ranges.
- `SymbolContext` sealed record — what symbols are active at a scene + their intensities.
- `MseEvaluator` pure-static — `Apply(symbolContext, tasteVectorIn) → tasteVectorOut`. Deterministic.
- Brother-locked manifest: `src/MyBrotherMemory/mse-v0/symbol-operators.json`.

**Definition of Done:** Same `(symbolContext, taste)` → byte-identical biased `TasteVector`. Manifest signed. AAD consumes `MseEvaluator` output.

**Falsifying gates:**
- G-MSE1: Replay determinism.
- G-MSE2: Tamper manifest → refusal.
- G-MSE3: Counterfactual — invoke `Lotus` vs `BrokenWheel` on same scene → distinct `TasteVector` outputs, distinct rendered palette/pacing.
- G-MSE4: Forbidden combinator — invoking symbols outside manifest → signed refusal.

**Trigger phrase:** *to be set.* Playwright env: `RUN_MSE_LOCK=1`.

### Phase 21 — Cinematic Entropy Engine (CEE) — **BE-14**

**Goal:** Narrative inevitability — scenes precipitate when accumulated tension crosses signed thresholds, instead of being authored.

**Primitives:**
- `TensionAccumulator` sealed record — per-civilization-region scalar tracking unresolved contradiction / suppressed truth / emotional debt.
- `ContradictionEdge` — between two `MythicAtom` nodes; raises tension when both held simultaneously.
- `InevitabilityThreshold` — brother-signed per archetype (riot, silence, migration, storm, score-fracture).
- `CeeStepper` pure-static — advances tension accumulators per scene; if `tension ≥ threshold` → emits `InevitableBeatProposal` to NES.
- **Internal Audience Twin** sub-module — refined R1 from review: a compile-time-only simulated viewer used by CEE to score predicted confusion/fatigue/awe. No live telemetry.

**Definition of Done:** Determinism + counterfactual: a fixture where tension is forced to threshold → CEE proposes the exact archetypal beat. NES integrates the proposal as a normal `BeatProposal`. Audience Twin output signed and reason-traced.

**Falsifying gates:**
- G-CEE1: Replay determinism over 1000 reruns of a 40-scene fixture.
- G-CEE2: Threshold crossing fires exact archetypal beat, reason-traced.
- G-CEE3: Lower tension below threshold → no inevitable beat fires (no false positives).
- G-CEE4: Audience Twin output is compile-time only; grep gate ensures no live-telemetry call sites.

**Trigger phrase:** *to be set.* Playwright env: `RUN_CEE_LOCK=1`.

### Phase 22 — Temporal Subjectivity Runtime (TSR) — **BE-15**

**Goal:** Different characters experience different time densities; runtime renders POV-specific cut tempo, motion blur, sound stretch.

**Primitives:**
- `SubjectiveTimeCurve` sealed record — `f(t_obj, rasa_dominant, attention, identity, livedState) → t_subj`. Closed-form (no learned weights).
- `TsrCompiler` pure-static — given `Character.NodeId + ObjectiveTimeline → SubjectiveTimeline`.
- `TsrRenderHints` — emits per-character cut-tempo / motion-blur / shutter-angle / sound-stretch overrides. RARG honours these as tier-independent hints.
- Coupling: ETS / E48 epic gains `SubjectiveTimeCurve` as an input.

**Definition of Done:** Same `(character, objectiveTimeline, livedState)` → byte-identical `SubjectiveTimeline`. Two characters in the same scene render with distinct measurable temporal hints, reason-traced.

**Falsifying gates:**
- G-TSR1: Replay determinism.
- G-TSR2: Two characters fixture — fear character at 3s scene experiences ≥30s subjective (within configured range); bliss character experiences ≤1s. Hints emitted match.
- G-TSR3: Tampered curve manifest → refusal.
- G-TSR4: Counterfactual — flip `livedState.existentialTension` low→high → measurable subjective-time slowdown.

**Trigger phrase:** *to be set.* Playwright env: `RUN_TSR_LOCK=1`.

### Phase 23 — Memory Sedimentation Engine (MSEng) — **BE-16**

**Goal:** PCDU extension — places/objects accumulate signed "geological" residue (memory strata, trauma fossils, mythic sediment) that biases future renders.

**Primitives:**
- `MemoryStratum` sealed record — `(LocationNodeId | ObjectNodeId, Layer, EventHash[], EmotionalDeposit, DecayCoefficient, SedimentationDepth, Timestamp_Logical, Sig)`.
- `TraumaFossil` — non-decaying stratum; persists across civilization timescales.
- `MythicSediment` — recurrence-amplified stratum; strengthens on re-invocation.
- `MsEngSedimenter` pure-static — `AppendStratum(event, location) → updatedPcduNode`.
- `MsEngAccessor` — `ReadStrata(location) → StratumStack`; consumed by AAD + ECPE + MSE.

**Definition of Done:** Append-only; signed Merkle chain over strata; decay curves deterministic. Same temple fixture queried at scene-N+50 returns strata in stable order with stable depths.

**Falsifying gates:**
- G-MSEng1: Append-only invariant — tamper historical stratum → chain hash fails.
- G-MSEng2: Trauma fossil never decays below floor across simulated 1000 logical-time ticks.
- G-MSEng3: Mythic sediment amplifies on re-invocation per signed amplification curve.
- G-MSEng4: AAD output for a sacred-temple location differs measurably from an identical-geometry blank-history temple. Reason-trace shows strata applied.

**Trigger phrase:** *to be set.* Playwright env: `RUN_MSENG_LOCK=1`.

### Phase 24 — `LivedState` Observer Core — **BE-17** *(the Bottleneck.txt finding)*

**Goal:** Install the missing observer-core primitive so meaning becomes *experienced*, not merely *verified*. This is the deepest phase in the plan and the one brother's research uniquely identified.

**Primitives:**
- `LivedState` sealed record — 7 fields per brother's research:
  - `Anticipation: double` (0..1)
  - `EmotionalInertia: ColorTripletEmotion`
  - `SymbolicSaturation: double` (0..1)
  - `MemoryActivation: IReadOnlyList<MemoryStratumRef>`
  - `IdentityResonance: double` (-1..1)
  - `ExistentialTension: double` (0..1)
  - `TranscendenceThreshold: double` (0..1)
  - + standard `Seed`, `KernelTraceId`, `SigBlake2B256`.
- `LivedStateAdvancer` pure-static — `Step(prev, sceneEvent, ecpeField, mseContext, msengStrata) → next`. Closed-form, deterministic.
- `PerObserverFrame` — for each scene, a `LivedState` per observer (named character POV + the implicit "audience observer" if Audience Twin active).
- **Cross-cutting wiring:**
  - AAD consumes `LivedState` (taste bends per observer).
  - BSE consumes `LivedState` (score bends per observer when POV is character-coupled).
  - TSR consumes `LivedState` (subjective time curve depends on `ExistentialTension`).
  - CCL gains a 6th axis: **Felt-Fidelity** — was the scene experienced (per the observer's `LivedState` trajectory) consistently with the AAD intent?

**Definition of Done:**
- `LivedStateAdvancer` deterministic; 1000-rerun byte-identical.
- Per-scene per-observer `LivedState` written to PCDU as a sibling claim.
- CCL Felt-Fidelity axis ships and is evaluated on Film#1 fixture.
- Counterfactual: same scene with `LivedState.ExistentialTension = 0.0` vs `0.9` → measurable AAD + BSE + TSR drift; CCL reports the drift as expected, not as a failure.
- Honesty marker present in the verification report: the system explicitly states "scene was felt with tension X, anticipation Y, transcendence-distance Z" — *not* "scene is rated 8.7/10".

**Falsifying gates:**
- G-LS1: Replay determinism.
- G-LS2: Tampered `LivedState` → load refusal signed.
- G-LS3: Cross-observer divergence — two observers in same scene produce two distinct `LivedState` trajectories, both signed.
- G-LS4: Felt-Fidelity drift detection — inject a deliberate mismatch (e.g., AAD intent Karuna, but `LivedState` trajectory ends in Hasya) → CCL flags it.
- G-LS5: No LLM call sites in `LivedStateAdvancer` (grep gate).
- G-LS6: Privacy budget integration — `LivedState` of a *real-person observer* (post-launch, hypothetical) requires frozen-scope per CIL constraint 4.

**Trigger phrase:** *to be set.* Playwright env: `RUN_LIVEDSTATE_LOCK=1`.

## 4. Deferred items (honest scoping)

Per the §5 review concerns sent to brother, the following are **explicitly deferred** out of this lock plan:

- **R1 Audience Twin (live telemetry version)** — defer indefinitely; manipulation risk + no signal pipeline. Compile-time twin lifted into Phase 21 only.
- **R2 Cinematic Genome System** — defer until Phases 19-24 ship; then "genome" emerges naturally as the canonical hash of `(AADAnchor, SymbolTable, EcpeSeed, MsEngStrata, LivedStateSchema)`.
- **R3 Mythogenesis Runtime** — restricted to deterministic recombination over brother-signed `MythicAtom[]` only; no de-novo myth generation; respects Law A12.

## 5. Brother-locked content slots (the canon work that cannot be automated)

| Slot | File | Phase blocked-on |
|------|------|-------------------|
| Symbol operator table | `src/MyBrotherMemory/mse-v0/symbol-operators.json` | 20 |
| Inevitability thresholds per archetype | `src/MyBrotherMemory/cee-v0/inevitability-thresholds.json` | 21 |
| `SubjectiveTimeCurve` reference points | `src/MyBrotherMemory/tsr-v0/time-curves.json` | 22 |
| Trauma-fossil / mythic-sediment amplification curves | `src/MyBrotherMemory/mseng-v0/sediment-curves.json` | 23 |
| `LivedState` field-weight constitution | `src/MyBrotherMemory/livedstate-v0/observer-constitution.json` | 24 |

Each slot is a JSON file with placeholder values + a brother-signature block. Until signed, each phase ships with `Status: stub — awaiting brother canon`.

## 6. Honest level model update

- **Level 1:** Deterministic Production Pipeline (ships Film#1 T720).
- **Level 2:** Cognitive Intelligence Layer (CIL — already locked in `COGNITIVE_LOCK_PLAN`).
- **Level 3:** Combined Level 1 + Level 2 (already locked in `LEVEL3_FUSION_PLAN`).
- **Level 4 (NEW):** Computational Metaphysics — Phases 19-24 of this plan.

Film#1 still ships on Level 1. Level 4 is **post-Film#1** work. Any claim that Cinema OS "feels" or "remembers as geology" before Phase 24 passes its gates is dishonest.

## 7. Honesty marker

This plan exists because brother's research (`AuditResearchBySreeni/`) identified frontiers my V5/V5b work could not see. The engineering shape (sealed records, pure-static kernels, falsifying gates, signed manifests) is mine; the ontology is brother's. Without brother's canon slots being filled, every phase ships as a structurally-correct empty shell — what brother named "structured emptiness". The fill of those slots is the long road from now to a Cinema OS that actually merits the word *felt*.
