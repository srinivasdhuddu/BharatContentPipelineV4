# 02 — Architectural Verdict — Substrate vs Failed Layer

> **Brother's truth (2026-05-21):** *"First movie flopped → that's why I built child → don't flip back."*
>
> **Architect's response:** Accepted. We do **not** rebuild on top of the FirstMovie layer.
> We **keep the substrate** that genuinely works, **quarantine** the failed FirstMovie layer, and build Bharat Cinema OS as a **new thin direction layer** over the substrate only.

---

## 1. The two halves of `src/` (honest split)

### HALF A — KEEP (working substrate, charter-compliant, do not rewrite)
| Cluster | Why it stays |
|---------|--------------|
| `SharedLibrary/` (Engagement, Pinterp, Telemetry, Pcdu, Receipts, Security, Voice, Style, FirstMovie director records, StoryBundle) | Kernels — locked + tested |
| `IntelligenceService/` (entities, repositories, EF migrations, controllers) | Generic intelligence persistence — story-agnostic |
| `ValidationService/` (Aesthetic, Brisque, Clip, InsightFace, PerceptualHash, SyncNet scorers) | Real scorers — model-agnostic |
| `AssetIntelligenceService/` (Drift, Provenance, Resolution, EfV2Stores, RegistrationDispatcher) | Real provenance + drift system — works |
| `AssetFactoryService/Services/` (AssetFactory, AssetMeshStore, AssetRegistry, NativityGuard, LinUCBBandit, ComfyUI bridge, Environment matte, GPTImage*) | Real generation orchestrator — works at the cell level |
| `CinemaOS/` (Ccg, Cpf, Cvs, Eci, Field, Music, Pcr, Reflect, Symbol, World) | Pure kernels (records + solvers) — no story coupling |
| `CinematicRenderService/` engines (Slideshow, Parallax2_5D, RealParallax2_5D, BlenderParametric, BlenderAutoDirected) + RenderQueue | Real render plumbing |
| `BlenderWorker/` | Real Blender bridge |
| `IndicTtsService/`, `VoiceService/` (Sarvam, ElevenLabs, IndicTts providers) | Real voice plumbing |
| `BgmService/`, `TimelineService/`, `TranslationService/`, `StyleService/`, `ScriptAnalyzerService/`, `SceneIntelligenceService/`, `MotionDirectorService/`, `LipSyncService/`, `LipSyncAnimatorService/`, `DepthService/`, `LayerSplitService/`, `EnvironmentFactoryService/`, `RiggingService/`, `ParallaxComposer/`, `LabService/`, `ContentService/`, `ScriptService/`, `NarrativeService/`, `YouTubeService/` | Service shells + real plumbing per audit |
| `ApiGateway/`, `client/`, `rcos-client/` | Surfaces |
| `tests/IntegrationTests/` (913 files, 4324/0/5 suite) | The audit log of truth — never touch |

These pass charter. They are **the sticks already sharpened**.

### HALF B — QUARANTINE (the failed FirstMovie layer — do not extend, do not call)
| Component | Verdict |
|-----------|---------|
| `OrchestratorService/Services/FirstMovie/FirstMovieRenderer.cs` | quarantine — flopped run-time |
| `OrchestratorService/Services/FirstMovie/FirstMovieProducer.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/FirstMovieParallaxDispatcher.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/FirstMovieEeveeXvfbDispatcher.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/FirstMovieCinematic3DDispatcher.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/FirstMovieAcceptanceVerifier.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/FirstMovieShotConcat.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/PhaseYTierGuard.cs` | quarantine |
| `OrchestratorService/Services/FirstMovie/TalkingHeadIRBuilder.cs` | quarantine — single-character monologue assumption baked in |
| `OrchestratorService/Controllers/FirstMovieController.cs` | quarantine |
| `AssetFactoryService/Services/FirstMovie/FirstMovieKeyframeService.cs` | quarantine |
| `AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs` | quarantine — fixed-character roster, not a journey film |
| `VoiceService/Services/FirstMovieSpeakerPresets.cs` | quarantine |
| `VoiceService/Controllers/FirstMovieVoiceController.cs` | quarantine |

**Quarantine rule (per Charter Law 15 — never delete):** files stay on disk, build still compiles, but **no Bharat Cinema OS code calls into them**. They become forensic record of "what we learned."

## 2. The new thin direction layer = Bharat Cinema OS

A **new namespace + new service** that:
- Calls **only** Half A substrate (never Half B).
- Owns **director / sequence / Telugu poetry / nativity** decisions which Film #1 actually needs (journey film, multi-location, multi-voice, multi-language).
- Replaces what FirstMovie tried to do — but with a journey-film design from day one, not a talking-head retrofit.

Proposed location: `src/BharatCinemaOSDirector/` (new sibling — does NOT touch existing services).

Sized:
- ~10–15 new files at first.
- Pure orchestration code. No new kernels (use SharedLibrary).
- No new render engines (use CinematicRenderService + BlenderWorker).
- No new asset generators (use AssetFactoryService cells).
- No new validators (use ValidationService scorers).
- No new voice providers (use VoiceService + IndicTtsService).

## 3. What was wrong with FirstMovie (so we never repeat it)

Honest post-mortem (paper, brother validates):

| Failure | Root cause | Bharat Cinema OS counter |
|---------|-----------|--------------------------|
| Talking-head only | `TalkingHeadIRBuilder` assumed one character monologue | Director plans **multi-shot multi-location journey** from day one |
| Voice was English-default | `FirstMovieSpeakerPresets` had no nativity routing | I-3 Nativity Voice Router (now binds to existing `VoiceProviderRegistry`, not new code) |
| No Telugu poetry layer | TTS got raw English script | I-2 Telugu Poetry DSL — between script and TTS |
| Rendering was tier-blind | `PhaseYTierGuard` allowed silent fallback | Render-tier permission scoped per FilmId (03a lock) |
| No location atlas | Every scene re-generated environments | I-7 Location Bake Atlas (over existing `ComfyUiEnvironmentMatteService`) |
| Acceptance was too lax | `FirstMovieAcceptanceVerifier` passed flopped output | New journey-film acceptance tied to brother's manual gate (`proceed brother render f1-tnarc-2026`) |

## 4. Innovation paper-lock CORRECTION

Each of I-1..I-10 now binds to **substrate** (Half A), never to FirstMovie (Half B):

| Innovation | NOW binds to (substrate) | Was wrongly going to bind to |
|------------|--------------------------|------------------------------|
| I-1 Narrative Bake Cache | extends `OrchestratorService/Services/EfRenderOutputCacheStore.cs` (already exists!) | re-invent from scratch |
| I-2 Telugu Poetry DSL | new layer **before** `IndicTtsService`/`VoiceService` | bypass everything |
| I-3 Nativity Voice Router | extends `VoiceService/Services/Providers/VoiceProviderRegistry.cs` | new service |
| I-4 YouTube Master Signer | extends `YouTubeService/` + reuses `SharedLibrary/Receipts` + `SharedLibrary/Security/IKeyProvider` | new signer |
| I-5 Brother-Trigger DSL | new in `BharatCinemaOSDirector/Gate/` | scattered |
| I-6 Character Bake Locker | extends existing `AssetRegistry.FindReusable` + receipt path (already deterministic-seed!) | new locker |
| I-7 Location Bake Atlas | extends `ComfyUiEnvironmentMatteService` (already shipping at 1920×1088) | new service |
| I-8 Per-Shot Engine Doctrine (Slideshow / Parallax2_5D-anim / RealParallax2_5D-anim / Tier-C EEVEE-xvfb / Tier-E Cycles) | reuses `Parallax2_5DEngine` + `RealParallax2_5DEngine` + `HeuristicRenderEnginePlanner` + new `ShotTierClassifier` + `RenderEngineRouterAdapter` | new pipeline |
| I-9 Asset Receipt | extends `RegistrationDispatcher` + `ProvenanceRecorder` (already exists!) | new receipts |
| I-10 Open-Weights Registry | new tiny file in `SharedLibrary/` | new service |

**Net new code under Bharat Cinema OS: very small.** Most innovations become **policies layered over working substrate**, not new services.

## 5. The corrected plan (in order)

| Step | Action | Touches |
|------|--------|---------|
| 1 | Brother accepts this verdict | paper only |
| 2 | I write `src/BharatCinemaOSDirector/00_README.md` declaring the substrate-only contract | new file |
| 3 | I read 5 substrate files in depth (read-only): `AssetFactory.cs`, `RegistrationDispatcher.cs`, `VoiceProviderRegistry.cs`, `ComfyUiEnvironmentMatteService.cs`, `Parallax2_5DEngine.cs` | no edits |
| 4 | I produce one `<Service>_REUSE_NOTES.md` per substrate cluster — what it gives us, what we don't need to build | new files |
| 5 | I produce a single `BharatCinemaOSDirector/PIPELINE_F1.md` showing exactly which substrate calls produce Film #1 sequence S1 (Chennai arrival, 4:30) | new file |
| 6 | Brother reviews. If accepted → say `proceed brother build director` → I write the first 2-3 director `.cs` files (sealed records, primary-constructor, `Ns="cinema.dir.<axis>"`). |
| 7 | Each director file ships with a Playwright gate before the next is added |

## 6. Money is still deferred

This whole plan still runs on RTX 3070 + free open weights. ComfyUI already does environment mattes locally. Existing code already does deterministic seeded generation. **No money needed to prove journey-film direction.**

## 7. Sticks-and-determination conclusion

> *కార్య దీక్షకు కర్ర కూడా ఆయుధమే.*

The substrate is your stick. The FirstMovie failure is your scar — kept visible so we never touch the same fire. Bharat Cinema OS is the new direction your stick learns to swing.

— Bharat Cinema OS Architect, no more flipping. 🪵
