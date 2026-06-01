# 05 — RUNTIMES (8 synchronised)

Cinema OS runs as 8 synchronised runtimes. UPC compiles
`PerformancePlan` and every runtime below consumes the same plan +
the same ENS tensor. This is what prevents departmental drift.

## 1. Performance Runtime
Owns: acting, facial emotion, lipsync, body language, eye focus,
silence choreography, emotional hesitation, breath.
Epic: E44 RPR + E35 CMS.
Tech: Blender 5.1 rigs, shape keys, drivers, Rhubarb-class lipsync
upgraded to phoneme-driven (not amplitude), local viseme model.

## 2. Environment Runtime
Owns: weather, particles, cloth, atmosphere, nature behaviour,
destruction, world movement, environmental emotion.
Epic: E36 MEI + E45 RVI.
Tech: Blender Geometry Nodes as procedural cinematic intelligence
(NOT asset scattering — emotional reality computation).

## 3. Cinematic Runtime
Owns: camera language, pacing, framing, focus, cuts, shot rhythm,
symbolic composition.
Epic: E37 DCA + E46 ETS.
Tech: Blender Python orchestration over EEVEE Next viewport;
emotion → framing/lens/motion rule engine.

## 4. Acoustic Runtime
Owns: BGM, sound physics, soundscape, leitmotifs, ambient acoustics.
Epic: E38 ESP.
Tech: JUCE (C++) + SuperCollider + Faust DSP + STK physical
modelling. NO SaaS music generators. NO copyrighted training
samples. Cinema OS owns its IP outright (see Law 6, file
`02_LAWS.md`).

## 5. World Runtime
Owns: persistence, memory residue, historical evolution between
scenes, civilization-scale state, locations remember trauma/joy.
Epic: E39 CMR.
Tech: PostgreSQL (canonical state) + Redis (fast emotional state
cache) + Neo4j (relationship graph) + Vector DB (semantic memory).

## 6. Narrative Runtime
Owns: thermodynamics, character pressure fields, relationship
dynamics, story emergence from imbalance.
Epic: E43 NES.
Tech: Python orchestration with NumPy/PyTorch tensors for state,
Rust runtime hot loop where needed, LangGraph for agent ensembles.
LLMs as narrators **only**, never as the brain.

## 7. Reflective Runtime
Owns: self-critique, audience simulation, emotional QA, pacing
fatigue detection, symbolic coherence check, attention-drift
prediction.
Epic: E51 CRC + E50 ACS.
Tech: multimodal classifiers over rendered frames; learned audience
emotional models; counterfactual reason-trace bolted onto UPC
output (re-uses CIL substrate from Cognitive-Lock P7–P12).

## 8. Asset Runtime
Owns: asset library, character identity, voice DNA, costume,
relationships, world packs, lighting presets, music themes,
narrative templates.
Epic: E40 PLE (nativity-grammar dispatch) + Asset Library V2 work.
Tech: Signed manifest (already shipped at A5 v0; needs V2 with
character/world persistence + relationship graph).

## Synchronisation contract

All 8 runtimes read from the same `PerformancePlan` produced by UPC
(E47), which itself reads ENS (E34). When any runtime mutates state,
the change is signed back into the bundle and other runtimes see it
on the next tick. No runtime owns emotion privately. ENS is the
shared truth.
