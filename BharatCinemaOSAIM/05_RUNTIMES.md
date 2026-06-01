# 05 — The Eight Synchronized Runtimes

← Back to [AIM.md](./AIM.md)

All eight runtimes read from the **same** `PerformancePlan` produced by the UPC (E47). No runtime has a side-channel to the data substrate. Departmental drift is prevented by contract, not by review.

---

## Runtime 1 — Performance

**Owns:** acting, facial emotion, lipsync, body language, eye focus, silence choreography, hesitation, breath.

**Epics:** [E44 RPR](./04_EPICS.md) + [E35 CMS](./04_EPICS.md).

**Tech:** Blender 5.1 rigs · shape keys · drivers · Rhubarb-class phoneme extraction · phoneme-driven viseme channels.

**Currently:** placeholder in A1/A2 (stick-figure pose deltas). Real rig pipeline is Phase C work. See [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) for the rig contract.

---

## Runtime 2 — Environment

**Owns:** weather, particles, cloth, atmosphere, nature, destruction, world movement.

**Epics:** [E36 MEI](./04_EPICS.md) + [E45 RVI](./04_EPICS.md).

**Tech:** Blender Geometry Nodes — **procedural cinematic intelligence**, not asset scatter. Light Linking for character-specific divine illumination. Bone-info-driven cloth and hair.

**Currently:** scaffolded; full participation logic lands in phases C–D. See [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §1.

---

## Runtime 3 — Cinematic

**Owns:** camera language, pacing, framing, focus, cuts, shot rhythm, composition.

**Epics:** [E37 DCA](./04_EPICS.md) + [E46 ETS](./04_EPICS.md).

**Tech:** Blender Python + EEVEE-Next viewport. Emotion → framing / lens / dolly motion through deterministic derivation.

**Currently:** A1 emits a static camera script as placeholder; real DCA derivation is Phase C.

---

## Runtime 4 — Acoustic

**Owns:** BGM, sound physics, soundscape, leitmotifs, ambient.

**Epics:** [E38 ESP](./04_EPICS.md).

**Tech:** JUCE (C++) + SuperCollider + Faust DSP + STK + FluidSynth (open-license banks only).

**Hard rule:** No SaaS music. No copyrighted training. Cinema OS owns the music IP outright.

**Currently:** [BgmService](../src/BgmService/About.md) integrates Pixabay Music for tracker-style placement; the procedural ESP stack is Phase D work.

---

## Runtime 5 — World

**Owns:** persistence, memory residue, history, civilization-scale state, locations that remember.

**Epics:** [E39 CMR](./04_EPICS.md).

**Tech:** SQL Server 2022 (canonical; container `bharat_sqlserver`, schemas `intel` / `ai` / `style` / `timeline`, ADR-0010 one-writer-per-schema) + Redis (fast cache) + Neo4j (relationship topology) + Vector DB Qdrant / Chroma (semantic memory, motif index). _PostgreSQL is not deployed; earlier doc revisions naming it were drift, corrected 2026-05-23._

**Currently:** persistence schemas exist (`intel`, `ai`, etc. — see [IntelligenceService](../src/IntelligenceService/About.md) and [AssetIntelligenceService](../src/AssetIntelligenceService/About.md)). Memory-residue mechanics are Phase D–E.

---

## Runtime 6 — Narrative

**Owns:** thermodynamics, character pressure, relationship dynamics, story emergence.

**Epics:** [E43 NES](./04_EPICS.md).

**Tech:** Python orchestration + NumPy/PyTorch pressure-field math + LangGraph for agent orchestration.

**Hard rule:** **LLMs are narrators, never the brain.** The narrative emerges from pressure-field evolution; an LLM may render a beat into dialogue but never decides what the beat is.

**Currently:** [NarrativeService](../src/NarrativeService/About.md) is the BNOS Cinematic Conductor today; the thermodynamic emergence logic itself is Phase E.

---

## Runtime 7 — Reflective

**Owns:** self-critique, audience simulation, emotional QA, pacing fatigue, symbolic coherence, attention-drift detection.

**Epics:** [E51 CRC](./04_EPICS.md) + [E50 ACS](./04_EPICS.md).

**Tech:** multimodal classifiers + learned audience models + counterfactual reason-trace.

**Currently:** [ValidationService](../src/ValidationService/About.md) ships a locked 6-scorer suite (Clip / InsightFace / SyncNet / Brisque / Aesthetic / PerceptualHash). The Audience Twin and full reflective regeneration loop are Phase E.

---

## Runtime 8 — Asset

**Owns:** asset library, character identity, voice DNA, costume, world packs, lighting, music themes.

**Epics:** [E40 PLE](./04_EPICS.md) + Asset Library V2.

**Tech:** signed manifest (Blake2b-256 + RSA) + relationship graph + content-addressed DAG (PCDU).

**Currently:**
- [AssetFactoryService](../src/AssetFactoryService/About.md) is the only asset producer in the mesh.
- [AssetIntelligenceService](../src/AssetIntelligenceService/About.md) tracks availability + readiness on schema `ai`.
- Pae/V1 (under `SharedLibrary/Intelligence/Pae/V1/`) implements deterministic procedural asset emission: humanoid / quadruped / reptile / bird / prop archetypes, material recipes, slot binders, scene composer, shot-render-script composer, cross-bind auditor.
- Full PCDU content-addressing across 221 cells is the AIM ledger work — see [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md).

---

## The lock-step contract

Each runtime exposes a `Derive(...)` or `Render(...)` method whose **only** input from the outside is the signed `PerformancePlan` and the relevant slice of the ENS tensor. There is no other inbound surface. This is how Law 3 (One ENS) and Law 4 (PerformancePlan is the only contract) are enforced structurally rather than procedurally.

```
                            ┌─ Performance Runtime
                            ├─ Environment Runtime
                            ├─ Cinematic Runtime
PerformancePlan + ENS  ─────┼─ Acoustic Runtime
   (signed, hashed)         ├─ World Runtime
                            ├─ Narrative Runtime
                            ├─ Reflective Runtime
                            └─ Asset Runtime
```

The bundle hash binds all eight outputs into one signed atom (innovation #5, see [10_INNOVATIONS_BEYOND_RESEARCH.md](./10_INNOVATIONS_BEYOND_RESEARCH.md)). Tampering with any single runtime's output breaks the whole bundle.

## What "synchronized" means

Synchronisation is not by coordination; it is by **single source of truth**. All eight runtimes derive their outputs from the same input frame (`PerformancePlan + ENS`). They do not call each other. They do not depend on each other's order. They run in parallel and re-converge at the bundle-signing step. Any disagreement between two runtimes is, by construction, a UPC bug — never a runtime bug.
