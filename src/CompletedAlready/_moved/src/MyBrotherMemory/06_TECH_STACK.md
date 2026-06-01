# 06 — TECH STACK

## Hardware target
RTX 3070 Laptop GPU. Target is **stylized realtime cinematic
intelligence**, not Pixar/UE5-Nanite photoreal. EEVEE Next at
1280×720 → 1920×1080 cinematic with volumetrics, stylized GI,
procedural ecosystems is the comfortable zone.

## Rendering layer
| Component | Role |
|-----------|------|
| Blender 5.1 | Runtime cinematic engine (NOT 3D art tool) |
| EEVEE Next | Default realtime cinematic renderer for all formats |
| Cycles | Premium hero shots only (T13) |
| Geometry Nodes | Procedural cinematic intelligence (worlds, ecosystems, emotional motion fields, NOT asset scattering) |
| Action Slots | Unified emotional state switching across body+camera+shader+FX |
| Light Linking | Character-specific divine illumination (mythology) |
| Bone Info GN | Emotion-reactive cloth, hair, costume from skeletal state |
| Sequencer + Compositor | Procedural cinematic nervous system (emotional cuts, runtime overlays, grading) |
| Python API | Cinema OS orchestration layer |

## Audio layer (owned IP, no SaaS)
| Component | Role |
|-----------|------|
| JUCE (C++) | Core realtime DSP audio engine; synths, reverb, runtime audio graph |
| SuperCollider | Programmable sound architecture; evolving atmospheres, generative motifs, sonic ecosystems |
| Pure Data | Visual procedural audio for reactive sound systems |
| Faust DSP | Advanced procedural DSP language; physical modelling |
| STK (Synthesis ToolKit) | Physical instrument simulation (strings, brass, wind, percussion) |
| Modal / waveguide synthesis | Material-based resonance |
| FluidSynth | MIDI rendering (open-license instrument banks only) |
| REAPER / LMMS | Local DAW backends if ever needed; never SaaS |

## Cognition layer
| Component | Role |
|-----------|------|
| CIL (Phases 7–12, already shipped) | Replayable inference cache, privacy-budget propagation, counterfactual reason-trace, signed `CognitiveBundleHash` |
| Local LLMs (Llama-class, Ollama-runtime) | Narrators / dialogue generators / symbolic-reasoning helpers; NEVER the brain |
| LangGraph | Agent orchestration for character ensembles |
| Custom transformer (long-term) | Cinema OS-specific symbolic-cognition model |
| Affective AI classifiers | Reflective runtime emotional QA |

## Data layer
| Component | Role |
|-----------|------|
| PostgreSQL | Canonical world/character/asset state |
| Redis | Fast emotional state cache |
| Neo4j | Relationship topology, character pressure graphs |
| Vector DB (Qdrant / Chroma) | Semantic memory, motif index, emotional callbacks |
| Asset Library V2 (signed manifest) | Character / world / costume / animation / lighting / music presets |

## Runtime substrate
| Component | Role |
|-----------|------|
| .NET 10 / C# | Deterministic kernel (SharedLibrary). Sealed records, primary-ctors, pure static classes, signed canonical JSON. |
| Python | High-level orchestration, AI glue, Blender Python control |
| Rust | Performance-critical simulation hot loops (state propagation, particle systems) when needed |
| FastAPI / WebSockets | Runtime control plane |

## Hard exclusions (no compromise)
- ❌ No SaaS music generators (Suno, Udio, MusicGen, Stable Audio).
- ❌ No SaaS video generators as final render path.
- ❌ No cloud TTS as the only voice path (Piper-class local is mandatory; cloud only as optional opt-in).
- ❌ No copyrighted training data we cannot prove provenance of.
- ❌ No "AI image + motion" as a Cinema OS format except Format 10
  slideshow (intentional illusion only).

## Stack choice rationale

The whole stack is selected to satisfy the **ownership + determinism
+ replayability** triple. Every Cinema OS frame must be reproducible
byte-for-byte from `(JobId, Seed, AssetLibraryHash, ENSTensorHash,
PerformancePlanHash, ModelWeightsHash)`. No external API can be part
of that hash chain.
