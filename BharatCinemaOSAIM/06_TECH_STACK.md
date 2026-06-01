# 06 — Tech Stack

← Back to [AIM.md](./AIM.md)

The Cinema OS tech stack is **concrete, not aspirational**. Every layer below names actual tools that are either in the codebase today or are the locked target for an upcoming phase.

## 1. Hardware target

**Primary:** RTX 3070 Laptop GPU (8 GB VRAM). All real-binary paths (Blender EEVEE-Next, Depth Anything V2 small, Indic-Parler-TTS bf16, Wav2Lip) are verified to coexist on this hardware.

**Burst:** Cloud A100 / H100 (RunPod, vast.ai) for hero passes and final renders. See [16_QUALITY_BUDGET_INNOVATION.md](./16_QUALITY_BUDGET_INNOVATION.md) for lane routing.

**Render-farm tier:** T720 cloud render at ~₹7,500 per 30-min hero film — see [15_FILM_ONE_LOCK.md](./15_FILM_ONE_LOCK.md).

## 2. Rendering layer

- **Blender 5.1** — runtime cinematic engine, not a 3D art tool. Driven by the Python API via shot-render scripts emitted from Pae/V1.
- **EEVEE-Next** — default realtime renderer for all formats F1–F30.
- **Cycles** — premium hero shots only (T13 + selected hero passes).
- **Geometry Nodes** — procedural cinematic intelligence. *Not* asset scatter; the GN graph **is** the environment behaviour.
- **Action Slots** — unified emotional state switching across rigs.
- **Light Linking** — character-specific divine illumination.
- **Bone-info GN** — emotion-reactive cloth, hair, costume.
- **Sequencer + Compositor** — procedural cinematic nervous system, scripted from Python.
- **Python API** — the orchestration layer; emitted scripts are deterministic ASCII byte streams (see [BlenderWorker](../src/BlenderWorker/About.md) and `SharedLibrary/Intelligence/Pae/V1/`).

## 3. Audio layer (owned IP, no SaaS)

| Tool | Role |
|---|---|
| JUCE (C++) | Realtime DSP audio engine |
| SuperCollider | Programmable sound architecture |
| Pure Data | Visual procedural audio |
| Faust DSP | Advanced procedural DSP |
| STK (Synthesis ToolKit) | Physical instrument simulation |
| Modal / waveguide synthesis | Material-based resonance |
| FluidSynth | MIDI rendering (open-license banks only) |

The hard exclusion is total: **no Suno, no Udio, no MusicGen, no Stable Audio, no copyrighted training data without provable provenance.** Music IP is wholly owned (Law 6).

## 4. Voice layer

- **Sarvam AI** — primary Indian-language TTS for production.
- **AI4Bharat Indic-Parler-TTS** — local CUDA sidecar via [IndicTtsService](../src/IndicTtsService/About.md).
- **Piper-class local TTS** — fallback for nativity lanes not covered above.
- **No cloud TTS as the only voice path** — Law 6 extension.

See [VoiceService](../src/VoiceService/About.md) for the .NET orchestration that fans out to the providers above.

## 5. Cognition layer

- **CIL (Cognitive Intelligence Layer)** — shipped P7–P12. Replayable inference cache (keyed on `seed ‖ modelVersion.weightsHash ‖ inputCanonicalHashBlake2b`), privacy-budget propagation, counterfactual reason-trace, signed `CognitiveBundleHash`. Always behind determinism, never in front.
- **Local LLMs** — Llama-class via Ollama. Used as **narrators / dialogue renderers / symbolic reasoners only**. Never the brain. Law 6 dialect: narrative emergence is owned by Runtime 6 (Narrative), not by an LLM.
- **LangGraph** — agent orchestration where multi-step prompting is needed.
- **Affective AI classifiers** — used inside the Reflective Runtime for emotional QA.

## 6. Data layer

| Store | Role |
|---|---|
| **SQL Server 2022** (container `bharat_sqlserver`, see [docker-compose.yml](../docker-compose.yml)) | Canonical world / character / asset state. One writer per schema: `intel` / `ai` / `style` / `timeline` (ADR-0010). |
| Redis | Fast emotional-state cache |
| Neo4j | Relationship topology |
| Vector DB (Qdrant / Chroma) | Semantic memory, motif index |
| Asset Library V2 | Signed manifest (Blake2b + RSA) — see `SqlServerAssetCache` |
| Hangfire SqlServer | Durable job state in [OrchestratorService](../src/OrchestratorService/About.md) |

> **Doc-drift note (2026-05-23, brother-corrected):** earlier revisions of this table named PostgreSQL as the canonical store. The actual runtime (docker-compose + connection strings + `SqlServerAssetCache` + Hangfire SqlServer per ADR-0010) is **SQL Server 2022**. PostgreSQL is **not** deployed. The code is the source of truth; this row is now aligned to it. Law 18 (truthful verdicts).

## 7. Runtime substrate (services + kernel)

- **.NET 10 / C#** — deterministic kernel: sealed records, primary constructors, pure static classes, canonical-JSON signers, Blake2b + RSA signing.
- **Python 3** — high-level orchestration (FastAPI services + Blender subprocess wrappers).
- **Node.js + Three.js + headless-gl** — only in [ParallaxComposer](../src/ParallaxComposer/About.md) (real 2.5D rendering).
- **Rust** — reserved for performance-critical hot loops if/when needed; not currently in use.
- **FastAPI / WebSockets / SignalR** — runtime control plane and real-time hubs (see [NarrativeService](../src/NarrativeService/About.md) and [OrchestratorService](../src/OrchestratorService/About.md) hubs).

## 8. Infrastructure

| Layer | Tool |
|---|---|
| Message bus | RabbitMQ (Blender job queue, cost-event sink) |
| Job durability | Hangfire on SqlServer |
| Telemetry | OpenTelemetry, distributed tracing |
| Metrics | Prometheus |
| Dashboards | Grafana |
| Container orchestration | Docker Compose (dev), production Kubernetes target |

## 9. The Bharat Engine — in-house subsystems beyond the substrate

> **Amended 2026-05-22.** Brother's reading: the substrate stack above (Postgres / Redis / Neo4j / .NET / Python / Blender) is **plumbing**, not innovation. The real engine differentiation lives in nine in-house subsystems below. Each is a sealed-record, pure-static, deterministic, signed component — not a wrapper around someone else's tool. Together they are **the Bharat Engine**.

| # | Subsystem | Replaces | Why this is innovation, not plumbing |
|---|---|---|---|
| BE-1 | **RARG** — Resolution-Adaptive Render Graph | manual per-tier scene re-export | One scene graph emits T720/T1080/T2K/T4K/T8K from a single seed-deterministic compile. See [`16_QUALITY_BUDGET_INNOVATION.md` §11](./16_QUALITY_BUDGET_INNOVATION.md). |
| BE-2 | **BPF** — Bharat Pixel Format | OpenEXR + sidecar metadata | Linear scene-referred EXR **plus** per-tile reason-trace UV channel **plus** signed bundle hash in one file. Tamper any pixel → signature breaks. No public tool combines pixel data + reason-trace + signature. |
| BE-3 | **RAS** — Rasa-Aware Sampler | uniform stratified sampling | GPU sampler biases ray samples toward E37-DCA attention wells. Deterministic on seed. 30-50% render-time cut at equal perceptual quality. Reason-trace `VL.render.sampler.ras` per shot. |
| BE-4 | **BU** — Bharat Upscaler | Topaz Video AI / Real-ESRGAN | IP-sovereign learned upscaler trained **only** on Bharat-rendered footage (license-clean). Seed-replayable inference; signed weights manifest. Topaz dependency removed. |
| BE-5 | **BAL** — Bharat Acoustic Lattice | convolution-reverb impulse responses | Wave-equation-on-grid acoustic field solver. The room is solved as a PDE every N frames. Deterministic; per-impulse reason-trace. No public film/game engine ships true wave-equation acoustics signed and deterministic. |
| BE-6 | **KVL** — Karana Verb Library | hand-authored pose blends | Sealed library of ~108 Indic acting verbs (Natyashastra karanas + Bharatanatyam mudras + cinema grammar). Each verb = deterministic blendshape-keyframe template. Fills `CharacterKit.PermittedVerbs`. |
| BE-7 | **CAS** — Cultural-Anisotropic Shader | per-nativity texture swaps | Per-nativity anisotropy term in material BRDFs (gold-in-Vrindavan ≠ gold-in-Lanka). Cultural drift becomes a computable axis on the shader, not just a palette. |
| BE-8 | **TRG** — Tile Render Graph | full-frame re-render on any change | Tile-grained PCDU subdivision; re-renders only changed tiles on prompt re-derive. Cache key per tile = blake2b256(tile_inputs). Iteration cost collapses. |
| BE-9 | **DW** — Determinism Watchdog | manual diff checks | Append-only Merkle log of every kernel input/output hash. Drift across runs → signed refusal at the kernel-tripwire boundary. The honest-fallback enum gains a real enforcer. |
| BE-10 | **BSE** — Bharat Score Engine | sample-library BGM / Suno-style autoregressive black-box music | Procedural raga-aware score composition driven by AAD `TasteVector` + E37 attention + E43 beats; physical waveguide synthesis for Indian classical instruments (bansuri, sitar, tabla, mridangam, veena, tanpura). Score is reason-traced, signed, replayable. **NOT a sample library; NOT a learned music transformer.** See [§17](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-11 | **CCL** — Cinematic Comprehension Layer | CLIP / Gemini-Vision-style black-box video understanding | Post-render self-audit. Every BPF pixel already knows which kernel decided it (per-tile reason-trace channel). CCL reads the rendered frames + the BPF reason-trace + the AAD intent → emits a signed `VerificationReport` proving the video did what it tried to do. **The video understands itself by construction.** See [§18](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-12 | **ECPE** — Emotional Continuum Physics Engine | per-character emotion parameters | Emotions as 9-channel scalar fields (navarasa) propagated FDTD-style over scene volume; residue deposits sign-stamped into PCDU; high-residue voxels become emotional gravity wells that bend later AAD/lighting/pacing. Closed-form deterministic; same math family as BAL. Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-13 | **MSE** — Mythic Symbol Engine | mood-board reference images | Symbols as executable `SymbolOperator` records with declared bounded field-effects on lighting / palette / frame-rhythm / viseme / emotion-channel. Brother-signed `symbol-operators.json` is canon. Deterministic biaser of AAD `TasteVector`. Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-14 | **CEE** — Cinematic Entropy Engine | hand-authored beats | Per-region tension accumulators + signed inevitability thresholds → emits `InevitableBeatProposal` to NES when thresholds cross. Includes a **compile-time-only** internal Audience Twin (no live telemetry, by design). Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-15 | **TSR** — Temporal Subjectivity Runtime | uniform scene tempo | Per-character `SubjectiveTimeCurve` (`t_subj = f(t_obj, rasa, attention, identity, livedState)`) → per-character cut-tempo / motion-blur / sound-stretch hints. Extension of ETS / E48. Closed-form; no learned weights. Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-16 | **MemSed** — Memory Sedimentation Engine | flat PCDU history | PCDU extension where locations/objects accumulate signed strata (memory, trauma fossils, mythic sediment) with deterministic decay/amplification curves. Same temple after 50 scenes renders measurably differently — and the receipt proves why. Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md). |
| BE-17 | **LivedState** — Observer Core *(Bottleneck.txt finding)* | nothing in public stack | Sealed record of 7 observer-relative fields (anticipation, emotional inertia, symbolic saturation, memory activation, identity resonance, existential tension, transcendence threshold). Cross-cutting: AAD/BSE/TSR consume it; CCL gains a 6th axis **Felt-Fidelity**. The grounding primitive that lets Cinema OS answer *"was this scene felt?"*, not just *"was this scene verified?"*. Post-Film#1 (Level 4). See [§20](./10_INNOVATIONS_BEYOND_RESEARCH.md) and [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](./20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md). |

All seventeen are work items in [`src/MyBrotherMemory/`](../src/MyBrotherMemory/). Each carries a Definition of Done, falsifying gates, and the standard `Ns = "VL.<subsystem>";` reason-trace. **BE-1..BE-11 are Level 1-3 engineering (Film#1 substrate). BE-12..BE-17 are Level 4 — Computational Metaphysics — locked in [`BharatCinemaOSAIM/20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md`](./20_COMPUTATIONAL_METAPHYSICS_LOCK_PLAN.md), Phases 19-24, scheduled post-Film#1. Film#1 still ships on the Level 1 substrate.**

---

## 10. Hard exclusions (the "no" list)

- ❌ No SaaS music generators (Suno, Udio, MusicGen, Stable Audio).
- ❌ No SaaS video generators as the final render path.
- ❌ No cloud TTS as the **only** voice path (local Piper-class mandatory as fallback).
- ❌ No copyrighted training data without provable provenance.
- ❌ No "AI image + motion-interpolation" as cinematic output, except F0 slideshow with explicit operator election.
- ❌ No `--force`, no `--no-verify`, no shortcut flags (Law 10).
- ❌ No LLM as the **brain** of narrative emergence (LLMs may render beats; they may not author them).

## 10. Why this stack

Two principles drive every choice on this page:

1. **IP sovereignty.** The output of Cinema OS must be defensible. That requires owning the music IP, owning the model weights paths (or having provable licence), owning the deterministic seed chain, owning the procedural emission. SaaS dependencies in the critical path are existential risks.
2. **Determinism.** Same `(seed, request, manifest)` → byte-identical output. This requires every layer to be replayable. CUDA non-determinism is bounded with `torch.use_deterministic_algorithms(True)` where used; floating-point drift is contained by post-engine rounding (1e-6) in the Scene Invention Layer.

Every other tradeoff (RTX 3070 instead of A100 for primary, EEVEE-Next instead of Cycles for primary, local LLMs instead of cloud) follows from those two.
