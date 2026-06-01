# 11 — Remaining Work

← Back to [AIM.md](./AIM.md)

Twelve work-streams cover everything that remains between current state and AIM. UX and additional test coverage are tracked under stream 11.

**Honest distance to AIM ≈ 25–30 %.**

---

## Stream 1 — Cinema-OS Data Substrate

**Where:** `SharedLibrary.Intelligence.Cinema.V1` + `SharedLibrary.Intelligence.Ens.V1`
**Phase:** B
**% complete:** **100 % (locked 2026-05-23, V5h)**

Items (all shipped):

- ✅ `EnsEmotionalTensor` record (8 axes, deterministic `Sample(beatId, seed)` via Blake2b-folded axis values, `TensorHashBlake2b` lineage) — `Ens/V1/EnsEmotionalTensor.cs` + `EnsEmotionalTensorSigner.cs`.
- ✅ `StoryCategory` enum (T1–T13) — `Cinema/V1/StoryCategory.cs`.
- ✅ `NativityLane` enum (17 lanes N01-N17) — `Cinema/V1/NativityLane.cs`.
- ✅ `OutputFormat` enum (F0–F30, 31 members; F0 = Slideshow, F1-F30 = RealPerformance; Cycles hero pass restricted to F13/F14/F18/F20) — `Cinema/V1/OutputFormat.cs`.
- ✅ `DimensionalStyle` enum (8 styles) — `Cinema/V1/DimensionalStyle.cs`.
- ✅ `CinemaOsRequest` signed record + `CinemaOsRequestSigner` (Assemble / Sign / Verify / TracePayload, canonical-JSON → Blake2b-256 → textbook RSA charter triple) — `Cinema/V1/CinemaOsRequest*.cs`.
- ✅ A1–A5 consume signed request via Phase A smoke (8/0/0 gate, real binaries + honest fallback per `08_HONEST_STATE.md`).
- ✅ Phase B Lock Gate (11 falsifying tests `G-PHB-1..11`) at `tests/StackDiscipline/PhaseBLockGate.cs`, env `RUN_PHASE_B_LOCK=1`, + Playwright fixture `tests/ux-audit/stack-discipline/05-phase-b-lock.spec.ts`.

---

## Stream 2 — UPC (the heart)

**Where:** `SharedLibrary.Intelligence.Upc.V1`
**Phase:** B+
**% complete:** **≈85 % (locked-at-substrate 2026-05-23, V5h)** — receipt + signer + 4-receipt convergence ladder all shipped & locked; runtime wire-through into Phase A still partial.

Items:

- ✅ `UpcPerformancePlanReceipt` sealed record (signed, canonical-JSON → Blake2b-256 → textbook RSA charter triple), `SchemaTag = "cinema.upc.plan.v1"` — `Upc/V1/UpcPerformancePlanReceipt.cs`.
- ✅ `UpcPerformancePlanSigner.Assemble(...)` (string-hash, 6 component slots: rig / camera / environment / bgm / vfx / lipsync) + `Sign` + `Verify`, `Ns = "cinema.upc.plan"`.
- ✅ `UpcPerformancePlanSigner.AssembleConverged(...)` Epic-G6 convergence ladder — accepts 4 **verified signed** upstream receipts (`CmsRigCurveReceipt`, `MeiEnvironmentReceipt`, `EspBgmReceipt`, `RviVfxReceipt`); asserts each is signed + beat-bound + source-tensor-bound; CMS additionally embodiment-bound; counterfactual safety guaranteed by binding constraints.
- ✅ Counterfactual / tamper refusal across all 6 component slots + 4 upstream layers, 22 falsifying tests in `tests/IntegrationTests/Upc/` (12 base + 10 convergence-ladder).
- ✅ Phase B+ Lock Gate (11 falsifying tests `G-PHBP-1..11`) at `tests/StackDiscipline/PhaseBPlusUpcLockGate.cs`, env `RUN_PHASE_B_PLUS_LOCK=1`.
- 🟡 Refactor Phase A E2E to consume signed `UpcPerformancePlanReceipt` end-to-end (not yet wired through OrchestratorService Sagas).
- 🟡 Sign `EmotionTensorHash` + `PlanHashBlake2b` into the BNOS Cinematic Conductor bundle graph (partial via PCDU; full Sagas wiring outstanding).

---

## Stream 3 — Performance / Acting

**Where:** `Runtime.Bpy.V2`, `Runtime.Lipsync.V2`, `Runtime.Motion.V2`
**Phase:** C
**% complete:** 0 % (Phase A emits stick-figure placeholder)

Items:

- 🟡 Skinned biped rig (humanoid) — Blender runtime, not shipped.
- 🟡 Facial rig + 52 ARKit-compatible blendshapes — Blender runtime, not shipped.
- 🟡 Real phoneme-driven lipsync (12-channel viseme map, Telugu + English) — Blender runtime, not shipped.
- ✅ **Motion grammar deltas: hesitation, tremor, breath, held beats** — deterministic contract shipped in `MotionGrammarDeriver` (`cinema.motion.grammar.v1`, archetype × ENS → 7 signed bias scalars), 7 facts in `tests/IntegrationTests/Cinema/MotionAndCamera/MotionGrammarDeriverTests.cs`, **locked by `PhaseCLockGate` (V5j 2026-05-23)**.
- ✅ **CMS rig curves** (5 axes: shoulder/breathing/eye-fixation/hesitation/balance) — `CmsRigCurveDeriver` + `CmsRigCurveSigner` (`cinema.cms.rigcurve.v1`), 21 facts in `tests/IntegrationTests/Cms/`, **locked by `PhaseCLockGate`**.
- 🟡 Eye-focus + attention-driven gaze runtime — not shipped.
- 🟡 Cloth / hair driven by emotional state via Bone-Info GN — not shipped.
- 🟡 Action Slots for unified emotional state switching — not shipped.

Spec for the rig contract: [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §2.

---

## Stream 4 — Environment / World Participation

**Where:** `Runtime.Env.V1` + Blender templates
**Phase:** C–D
**% complete:** 0 % ([EnvironmentFactoryService](../src/EnvironmentFactoryService/About.md) emits scaffold templates; participation logic missing)

Items:

- 🟡 Geometry-Nodes procedural ecosystem — Blender runtime, not shipped.
- 🟡 Wind / fog / particles react to ENS runtime — Blender runtime, not shipped.
- 🟡 Light Linking for character-specific divine illumination — not shipped.
- 🟡 Symbolic environmental motion — not shipped.
- ✅ **`EnvironmentParticipation.Derive(...)`** — deterministic contract shipped in `EnvironmentParticipationDeriver` (`cinema.env.participation.v1`, each env axis driven by exactly 2 ENS axes: wind=Tension+WarPressure, fog=Grief+Fear, light=Divinity+Hope), 4 facts in `tests/IntegrationTests/Cinema/MotionAndCamera/EnvironmentParticipationDeriverTests.cs`, **locked by `PhaseCLockGate` (V5j 2026-05-23)**.

Spec for reactivity grammar: [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §1.

---

## Stream 5 — Cinematic / Camera

**Where:** `Runtime.Camera.V1` + Blender VSE / Compositor
**Phase:** C–D
**% complete:** 0 % (A1 emits static-camera script)

Items:

- ✅ **`CinematicAttention.Derive(...)` — emotion → framing / lens / dolly** — deterministic contract shipped in `CinematicAttentionDeriver` (`cinema.camera.intent.v1`, 5 outputs: framing-tightness / lens-focal-norm / pacing-tempo / dwell-ratio / vertical-intent), 6 facts in `tests/IntegrationTests/Cinema/MotionAndCamera/CinematicAttentionDeriverTests.cs`, **locked by `PhaseCLockGate` (V5j 2026-05-23)**.
- 🟡 Emotion-driven cuts (runtime) — not shipped.
- 🟡 Compositor grading per emotional state — not shipped.
- 🟡 Pacing-curve / silence intelligence runtime — not shipped.
- 🟡 Symbolic composition / framing rules in Blender runtime — not shipped.

---

## Stream 6 — Acoustic / Music (IP-sovereign)

**Where:** `Runtime.Music.V1` + JUCE / SuperCollider / Faust / STK backends
**Phase:** D
**% complete:** ~25 % (E38 ESP contract layer **shipped + locked V5k** — `EspBgmReceipt` `cinema.esp.bgm.v1`, `EspBgmSigner` `cinema.esp.bgm`, deterministic 4-axis BGM-physics map from ENS tensor, charter-signed; real JUCE/STK waveguide synth runtime still 0 %)

Items:

- ✅ `EspBgmReceipt` + `EspBgmSigner.Assemble/Sign/Verify` (E38) — contract locked under [`ConvergenceLayersLockGate`](../tests/StackDiscipline/ConvergenceLayersLockGate.cs) G-CVL-1/2/4/8/9/10/11/12.
- ✅ `SoundPhysicsDeriver` (`cinema.esp.physics`) + `MotifLibrarySigner` (`cinema.esp.motiflib`) + `EspBgmSynthesiser` (`cinema.esp.synth`) + `EspMixedBgmRenderer` (`cinema.esp.mixed-bgm`) shipped at signer level.
- 🟡 `MotifEngine`, `HarmonicEngine`, `ScaleModulation` — adaptive BGM synthesis driven by `PerformancePlan` beat list (runtime).
- 🟡 JUCE C++ realtime DSP integration.
- 🟡 SuperCollider scriptable sound architecture.
- 🟡 Faust DSP for advanced filters.
- 🟡 STK for physical instrument simulation.
- ✅ No SaaS in critical path (Law 6).

---

## Stream 7 — World Persistence & Narrative Emergence

**Where:** `Runtime.World.V1` + `Runtime.Narrative.V1`
**Phase:** D–E
**% complete:** ~15 % (schemas exist in [IntelligenceService](../src/IntelligenceService/About.md) and [AssetIntelligenceService](../src/AssetIntelligenceService/About.md); thermodynamic emergence absent)

Items:

- World state DAG ledger (PostgreSQL + Neo4j).
- Memory residue tracking (Vector DB).
- Relationship persistence.
- Narrative thermodynamics simulation (character pressure fields).
- LangGraph orchestration of narrator-LLM rendering of beats.

---

## Stream 8 — Reflective Critique & Policy

**Where:** `Runtime.Reflection.V1` + `Runtime.Policy.V1`
**Phase:** E
**% complete:** ~25 % (NoIllusion E33 contract layer **shipped + locked V5l**; [ValidationService](../src/ValidationService/About.md) ships 6-scorer suite; Audience Twin + regeneration absent)

Items:

- ✅ NoIllusion E33 contract layer — `NoIllusionContractReceipt` `cinema.contract.noillusion.v1`, `NoIllusionContractSigner` `cinema.contract.noillusion`, Law-1 spine refuses 10 forbidden "illusion-family" kinds; BGM must be `adaptive-orchestrated`, VFX must be `runtime-emergent`. Locked under [`StandingContractsLockGate`](../tests/StackDiscipline/StandingContractsLockGate.cs) G-SC-1/2/3/4/5/6.
- ✅ ValidationService 6-scorer suite shipped.
- 🟡 Reflection layer (emotional QA, audience simulation, counterfactual A/B scoring, regeneration loop) — runtime.
- 🟡 Policy kernel (hard constraints per StoryCategory × Audience) — runtime.
- 🟡 Engagement orchestration across policy packs.
- 🟡 Audience-twin model.

---

## Stream 9 — VFX & Symbolic Language

**Where:** `Runtime.Vfx.V1`
**Phase:** D–E
**% complete:** ~30 % (E45 RVI + E42 SML + E37 DCA contract layers **shipped + locked V5k**; runtime procedural shader/particle stage still 0 %)

Items:

- ✅ RVI (Runtime VFX Intelligence) — `RviVfxReceipt` `cinema.rvi.vfx.v1`, `RviVfxSigner` + `VfxIntelligenceDeriver` `cinema.rvi.vfx`, 4-axis emotion → VFX activation (aura / particle / volumetric / destruction); locked under [`ConvergenceLayersLockGate`](../tests/StackDiscipline/ConvergenceLayersLockGate.cs) G-CVL-1/2/5/8/9/10/11/12.
- ✅ SML (Symbolic Motion Lexicon) — `SmlMotionReceipt` `cinema.sml.motion.v1`, `SmlMotionSigner` + `SymbolicVerbDeriver` `cinema.sml.motion`, archetype-driven motion symbolism (Hero / Villain / Neutral); locked G-CVL-1/2/6/9/10/12.
- ✅ DCA (Directorial Curvature Attention) — `DcaAttentionReceipt` `cinema.dca.attention.v1`, `DcaAttentionSigner` `cinema.dca.attention`, Cut / Push / Pull / Dwell ladder from ENS curvature + intensity-delta; locked G-CVL-1/2/7/9/13.
- 🟡 Symbolic lexicon (full token vocabulary beyond 3 archetypes).
- 🟡 Emotion-to-VFX mapping rules — runtime shader/particle stage.
- 🟡 Contextual VFX triggers (Law 1, attestation #8) — runtime.

---

## Stream 10 — Asset Library V2 & Procedural Engine

**Where:** `SharedLibrary.Intelligence.Asset.V2` + `Pae/V2`
**Phase:** C
**% complete:** ~40 % (V1 shipped + Pae/V1 procedural emission landed; V2 PCDU content-addressing pending)

Items:

- Character identity hash across films + nativities.
- Voice DNA.
- Costume layering.
- World packs + lighting presets + music themes.
- ProceduralAssetEngine extensions (humanoid + quadruped + reptile + bird + prop already shipped).
- **PCDU content-addressed DAG** — the AIM ledger work.

Spec: [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md).

---

## Stream 11 — Operations & Telemetry

**Where:** Services layer + infra
**Phase:** ongoing
**% complete:** ~50 % (Hangfire + OpenTelemetry + Prometheus + Grafana wired; Cinema-specific KPIs absent)

Items:

- Cost tracking per film / lane (COST.Bridge ledger).
- Cloud-GPU guardrails (4-layer idle-stop). See [16_QUALITY_BUDGET_INNOVATION.md](./16_QUALITY_BUDGET_INNOVATION.md).
- Render-farm integration.
- Performance budgets per tier / stage.
- Real-binary launch infrastructure.
- Cinema-specific dashboards.

---

## Stream 12 — Long-horizon Innovation

**Where:** `Runtime.Cpbr.V1` + `Runtime.Erse.V1`
**Phase:** F
**% complete:** 0 %

Items:

- Full emotional physics (CPBR — Cinematic Physics Beyond Realism).
- Full Mythogenesis (ERSE — Cinematic Possibility Exploration).
- Full 221 matrix validation across all (story, nativity) cells.
- VFX discovery loop.
- Cultural-lane fidelity validation across all 17 lanes.

---

## Summary table

| # | Stream | Phase | % done |
|---|---|---|---|
| 1 | Cinema-OS Data Substrate | B | 0 |
| 2 | UPC | B+ | **85 (locked V5h)** |
| 3 | Performance / Acting | C | **35 (contract locked V5j, runtime 0)** |
| 4 | Environment / World | C–D | **25 (contract locked V5j, runtime 0)** |
| 5 | Cinematic / Camera | C–D | **25 (contract locked V5j, runtime 0)** |
| 6 | Acoustic / Music | D | 0 |
| 7 | World Persistence + Narrative | D–E | 15 |
| 8 | Reflective Critique + Policy | E | 10 |
| 9 | VFX + Symbolic | D–E | 0 |
| 10 | Asset V2 + PCDU | C / AIM | 40 |
| 11 | Operations + Telemetry | ongoing | 50 |
| 12 | Long-horizon | F | 0 |

Weighted by criticality (heart epics weighted 2×), the aggregate is ~25–30 %. Same number as [08_HONEST_STATE.md](./08_HONEST_STATE.md) §5 — sanity-checked.

## How streams unblock

- Stream 1 unblocks Stream 2 (UPC needs the request type).
- Stream 2 unblocks Streams 3, 4, 5, 9 (every runtime needs `PerformancePlan`).
- Streams 3, 4, 5, 6 unblock Stream 7 (persistence needs real outputs to persist).
- Stream 7 unblocks Stream 8 (reflection needs real persisted artefacts to critique).
- Stream 8 unblocks Stream 12 (long-horizon innovation requires reflective regeneration loop).
- Stream 10 unblocks the AIM ledger (PCDU is the load-bearing infrastructure).

There is no "skip ahead" path. The order is the order.
