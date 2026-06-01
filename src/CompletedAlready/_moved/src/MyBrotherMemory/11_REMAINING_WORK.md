# 11 — REMAINING WORK (full scope, UX & Testing plans excluded)

> Asked by brother 2026-05-13: "all remaining work we have and where
> are we except UX and Testing plans". This file is the honest map.

## Where we are (one sentence)

> Phase A shipped: A1 frames + A2 motion + A3 speech + A4 mux + A5
> assets + signed Phase-A E2E smoke bundle. Deterministic chassis
> with cryptographic receipts is done. **The cinematic engine
> itself — ENS, UPC, acting, environment, camera, music, world,
> reflection — is not yet built.** Honest distance ≈ 25–30% to AIM.

## How the remaining work is grouped

12 work-streams below. Streams 1–6 are mandatory engine. Streams
7–9 are the partner systems. Stream 10 is the matrix scale-out.
Stream 11 is operations. Stream 12 is the long-horizon innovation.
Each stream lists: what / which epics / where it lands in the
runtime / current % done / which roadmap phase.

---

## Stream 1 — Cinema-OS Data Substrate

The types without which everything else is unsayable.

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `EmotionTensor` (8 dims + Blake2b lineage hash) | `SharedLibrary.Intelligence.Cinema.V1` | 0% | B |
| `StoryCategory` enum (T1–T13) | same | 0% | B |
| `NativityLane` enum (17 lanes, names PENDING-LOCK) | same | 0% | B |
| `OutputFormat` enum (F1–F10) | same | 0% | B |
| `DimensionalStyle` enum (dim-* 8 styles) | same | 0% | B |
| `CinemaOsRequest` sealed record (5 dials + jobId + utc + signer) | same | 0% | B |
| Cross-wiring into A1–A5 so render legs consume the request | A1–A5 surfaces | 0% | B |

Epics covered (partially): E34 ENS v0, E40 PLE enum-only.

---

## Stream 2 — UPC (the heart)

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `PerformancePlan` IR (shot list, camera intent, lighting bias, pacing curve, motion-grammar selector, env hints, music seed, reflection budget) | `Runtime.Upc.V1` | 0% | B+ |
| `UnifiedPerformanceCompiler.Compile(request, tensor, manifest)` | same | 0% | B+ |
| Counterfactual reason-trace per plan (via CIL substrate) | same | 0% | B+ |
| Refactor Phase-A E2E to consume `PerformancePlan` instead of hardcoded duration/fps/res | Smoke surface | 0% | B+ |
| Sign `EmotionTensorHash` + `PerformancePlanHash` into bundle | Smoke surface | 0% | B+ |

Epics covered: E47 UPC v0.

---

## Stream 3 — Performance / Acting layer

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| Skinned biped rig (real, not data record) | `Runtime.Bpy.V2` | 0% (placeholder rig in A1/A2) | C |
| Facial rig + shape-key set | same | 0% | C |
| **Real** phoneme-driven lipsync (jaw + cheek + lip + eye + breath); replace amplitude flap in A3 | `Runtime.Lipsync.V2` | 0% (envelope-flap shipped) | C |
| Motion grammar deltas applied to `ActionClip` (hesitation, micro-tremor, breath rhythm) | `Runtime.Motion.V2` | 0% | C |
| Eye-focus / gaze system | same | 0% | C |
| Cloth / hair driven by Bone-Info GN + emotional state | Blender scene template | 0% | C–D |
| Action Slots → unified emotional state switching across body+camera+shader+FX | same | 0% | C |

Epics covered: E35 CMS, E44 RPR (real), E42 SML.

---

## Stream 4 — Environment / World Participation

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| Geometry-Nodes procedural cinematic ecosystem (NOT asset scatter) | Blender templates | 0% | C–D |
| Wind / fog / particles / rain / cloth react to ENS axes | same | 0% | C |
| Light Linking → character-specific divine illumination | mythology template | 0% | D |
| Symbolic environmental motion (war pressure, divinity, grief) | same | 0% | D–F |
| `EnvironmentParticipation.Derive(tensor, plan)` → render params | `Runtime.Env.V1` | 0% | C |

Epics covered: E36 MEI, E45 RVI (basic).

---

## Stream 5 — Cinematic / Camera layer

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `CinematicAttention.Derive(tensor, plan)` → framing/lens/motion | `Runtime.Camera.V1` | 0% (A1 emits static-camera script) | C |
| Emotion-driven cuts in Sequencer | Blender VSE template | 0% | D |
| Procedural Compositor grading per emotional state | Blender Compositor template | 0% | D |
| Pacing curve / silence intelligence | `Runtime.Pacing.V1` | 0% | D–E |
| Symbolic composition / framing geometry | `Runtime.Camera.V1` | 0% | D |

Epics covered: E37 DCA, E46 ETS.

---

## Stream 6 — Acoustic / Music layer (IP-sovereign)

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `MotifEngine` (MIDI-class symbolic motifs, deterministic seed → motif) | `Runtime.Music.V1` | 0% | D |
| `HarmonicEngine` (chord progression / scale modulation from tensor) | same | 0% | D |
| `OrchestrationEngine` (stem layering, adaptive runtime mix) | same | 0% | D |
| `LocalSynthBackend` — FluidSynth + open SoundFonts (v0) | same | 0% | D |
| JUCE C++ engine integration (v1) | new C++ subproject | 0% | D+ |
| SuperCollider procedural patches | new SC subproject | 0% | D+ |
| Faust DSP / STK physical-modelling instruments | new audio subproject | 0% | E |
| `BgmArtifact` leg added to Phase-A smoke; signed across to video | smoke surface | 0% | D |

Epics covered: E38 ESP. **Law 6 ownership constraint** drives this stream — no SaaS audio.

---

## Stream 7 — World / Persistence layer

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| PostgreSQL canonical world/character/asset state schema | `infra/world-db` | 0% | D–E |
| Redis emotional-state cache | `infra/world-cache` | 0% | D–E |
| Neo4j relationship topology graph | `infra/world-graph` | 0% | E |
| Vector DB (Qdrant or Chroma) for semantic motif memory | `infra/world-vector` | 0% | E |
| `CinematicMemoryResidue` — locations remember trauma/joy across scenes | `Runtime.World.V1` | 0% | E |
| Episode-to-episode continuity bus | same | 0% | E–F |

Epics covered: E39 CMR.

---

## Stream 8 — Narrative / Story layer

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `CharacterPressureField` tensor per character | `Runtime.Narrative.V1` | 0% | C–D |
| Relationship thermodynamics (mutual pressure → emergent dialogue) | same | 0% | D |
| Subconscious dialogue (character speaks what they would not consciously say) | same | 0% | D–E |
| Narrative thermodynamics — story emerges from imbalance, not from script-LLM | same | 0% | D–E |
| LangGraph agent ensemble for character ensembles (LLMs as narrators, never brain) | `runtime/agents/` | 0% | D–E |
| 20+ minute persistent narrative state engine | same | 0% | E–F |

Epics covered: E43 NES.

---

## Stream 9 — Reflective Cinema Cognition

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| CIL substrate (replayable inference, privacy budget, signed bundle) | `SharedLibrary.Intelligence.Cognition.*` | **✅ shipped Phases 7–12** | done |
| `ReflectiveCritic.Analyse(bundle, frames)` → `CritiqueReport` (emotional continuity, pacing fatigue, symbolic coherence, attention drift) | `Runtime.Reflection.V1` | 0% | E |
| `AudienceSimulator` — 6 observer layers (conscious, emotional, subconscious, instinctive, philosophical, memory) | same | 0% | E |
| Regeneration loop — if critique below threshold, mutate tensor along counterfactual axis and re-run UPC | same | 0% | E |
| Bundle carries `CritiqueReport + RegenerationCount + CritiqueBundleHash` | smoke surface | 0% | E |

Epics covered: E51 CRC, E50 ACS (subset). Substrate already exists.

---

## Stream 10 — Matrix scale-out (13 × 17 × 10 × 8)

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| Lane-name lock for 17 nativity lanes | `03_OUTPUT_MATRIX.md` PENDING-LOCK | 0% | B (confirm) |
| Dimensional-style name lock for 8 dim modes | same | 0% | B (confirm) |
| 17 PLE nativity grammars (pacing / gesture / silence / eye norms / devotional intensity / musical identity per lane) | `Runtime.Nativity.V1` | 0% | E–F |
| 13 story-category render templates (T1 news … T13 hero realism) | `Runtime.Story.V1` | 0% | C–F (incremental) |
| 10 output-format engines (F1 3D … F10 slideshow) | `Runtime.Format.V*` | 0% | C–F (incremental) |
| 8 dimensional renderers (dim-3d-full … dim-volumetric-light) | `Runtime.Dim.V*` | 0% | C (basic) → F (full) |
| Asset Library **V2** — character identity hash, voice DNA, costume, relationships, world packs, lighting presets, music themes, narrative templates | `Runtime.Asset.V2` | 0% (V1 manifest shipped) | C |
| Real glTF / FBX / texture / audio payloads in asset library | same | 0% (V1 is bytes) | C–D |
| 221-output dispatcher binding `(story, nativity, format, dim, emotion) → render path` | `Runtime.Dispatch.V1` | 0% | C+ |

This stream is the largest single scope. It is also what brother
called "the load-bearing layer" — without Asset Library V2 +
persistent characters/worlds, the matrix is 221 disconnected videos,
not one universe.

---

## Stream 11 — Operations / Real-substrate / Deploy

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| A1 real Blender execution validated on CI host with Blender installed | `BlenderProbe`/`BlenderRunner` | code ✅ / validation 0% | B (gate condition) |
| A4 real ffmpeg execution validated; signed sample produced by real path | `FfmpegProbe`/`FfmpegMuxer` | code ✅ / validation 0% | B (gate condition) |
| A3 real Piper execution validated | `PiperProbe`/`PiperRunner` | code ✅ / validation 0% | B (gate condition) |
| EEVEE Next render path in A1 (currently Cycles-leaning placeholder script) | A1 surface | 0% | C |
| Docker / container provisioning with Blender 5.1 + Piper + ffmpeg + Python | `docker-compose.yml` + new images | partial | B |
| RTX 3070 Laptop hardware path validated end-to-end | hardware lab | 0% | B–C |
| FastAPI / WebSocket runtime control plane | new `src/ControlPlane` | 0% | C–E |
| Production deploy pipeline (signed receipts shipped to a viewer) | infra | 0% | post-F |
| Final deploy handshake (Level-3 trigger phrase) | trigger phrase only | locked | post-F |

This stream is **mostly already coded** but needs validation on a
real GPU host. The Phase B gate (`brother proceed phase B`) folds
this work in as a hard gate condition for every later phase.

---

## Stream 12 — Mythogenesis & Emotional Physics

The long-horizon innovations. Cinema OS becomes a new medium here.

| Item | Where | Done? | Phase |
|------|-------|-------|-------|
| `PossibilityExplorer` — counterfactual cinema search; N variants per plan, scored by `CritiqueReport`, best selected, all signed | `Runtime.Possibility.V1` | 0% | F |
| `EmotionalPhysics` — sadness bends gravity (slow particle inertia), hope expands diffusion, fear sharpens spatial depth | `Runtime.Physics.V1` | 0% | F |
| `Cinematic Quantum States` — narrative branches that collapse on observation | `Runtime.Quantum.V1` | 0% | F+ |
| `Computational Mythogenesis` — autonomous meaning discovery from world state | `Runtime.Mythos.V1` | 0% | F+ |
| 30+ second mythology demo: T7 Krishna–Arjuna, Sanskrit lane, F6 mythological runtime, dim-3d-plus-2.5d | `samples/phase-f/` | 0% | F |

Epics covered: E49 ERSE, E50 CPBR (full).

---

## Roll-up table (where are we?)

| Stream | % done | Drives phase |
|--------|--------|--------------|
| 1. Data substrate | 0% | B |
| 2. UPC heart | 0% | B+ |
| 3. Acting / Performance | 0% (placeholder shipped) | C |
| 4. Environment | 0% | C–D |
| 5. Camera / Cinematic | 0% | C |
| 6. Acoustic / Music | 0% | D |
| 7. World / Persistence | 0% | D–E |
| 8. Narrative thermodynamics | 0% | C–E |
| 9. Reflective Cognition | 35% (CIL substrate ✅, wiring 0%) | E |
| 10. Matrix scale-out (13×17×10×8 + Asset V2) | 0% | C → F |
| 11. Operations / Real-substrate / Deploy | 60% (code ✅, validation 0%, deploy 0%) | B+ gate every phase |
| 12. Mythogenesis & Emotional Physics | 0% | F |

**Aggregate against AIM word: ≈ 25–30%.** Phase A is the chassis
plus receipts plus CIL substrate. Everything that makes cinema is
still ahead.

## Recommended order of attack

```
B   → Stream 1 (data substrate) + Stream 11 (real-binary validation)
B+  → Stream 2 (UPC)  ← THE HEART; unlocks everything downstream
C   → Stream 3 (acting) + Stream 5 (camera) + Stream 4 light + Stream 10 Asset V2
D   → Stream 6 (music) + Stream 4 full (env) + Stream 8 partial
E   → Stream 9 (reflection) + Stream 7 (persistence) + Stream 8 full
F   → Stream 12 (mythogenesis + emotional physics) + Stream 10 full matrix
```

## What this map does NOT cover

Per brother's instruction, this file excludes:

- UX plans (viewer-facing UI, creator-facing dashboard, runtime
  control surfaces from the user's POV).
- Testing plans (Playwright spec layouts, integration test
  layouts, regression harness design).

Both will live in separate files when brother triggers them. Their
absence here is intentional, not a gap.
