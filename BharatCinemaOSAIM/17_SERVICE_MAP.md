# 17 â€” Service Map

â† Back to [AIM.md](./AIM.md)

Cinema OS today is implemented across ~30 microservices plus the deterministic `SharedLibrary` kernel. Each service has its own `About.md` linked below.

---

## Tier 0 â€” Kernel

| Folder | Role | About |
|---|---|---|
| `SharedLibrary` | Deterministic kernel. Sealed records, signers, Pae/V1 procedural engine, CIL substrate, Phase A primitives, 221 matrix. | [About](../src/SharedLibrary/About.md) |

---

## Tier 1 â€” Gateway / Ingress

| Service | Role | About |
|---|---|---|
| ApiGateway | Only ingress; HTTP fan-out to services. | [About](../src/ApiGateway/About.md) |

---

## Tier 2 â€” Orchestration & Cognition

| Service | Role | About |
|---|---|---|
| OrchestratorService | Master Saga + Hangfire + COST.Bridge sink. | [About](../src/OrchestratorService/About.md) |
| NarrativeService | BNOS Cinematic Conductor (ADR-0012). | [About](../src/NarrativeService/About.md) |
| IntelligenceService | Narrative-intelligence persistence (schema `intel`). | [About](../src/IntelligenceService/About.md) |
| SceneIntelligenceService | Scene-graph and beat intelligence. | [About](../src/SceneIntelligenceService/About.md) |
| AssetIntelligenceService | Asset availability + readiness (schema `ai`). | [About](../src/AssetIntelligenceService/About.md) |

---

## Tier 3 â€” Asset & Style

| Service | Role | About |
|---|---|---|
| AssetFactoryService | Only asset producer in the mesh. | [About](../src/AssetFactoryService/About.md) |
| StyleService | LoRA style registry (Ravi Varma, Pattachitra, Madhubani, Anime Myth â€¦). | [About](../src/StyleService/About.md) |
| ContentService | Content lifecycle. | [About](../src/ContentService/About.md) |
| ScriptService | Script storage + lifecycle. | [About](../src/ScriptService/About.md) |
| ScriptAnalyzerService | (Scaffold, intentionally narrow.) | [About](../src/ScriptAnalyzerService/About.md) |

---

## Tier 4 â€” Render Path

| Service | Role | About |
|---|---|---|
| CinematicRenderService | Render orchestration in front of Blender. | [About](../src/CinematicRenderService/About.md) |
| BlenderWorker | Real Blender headless + diagnostic FFmpeg fallback. | [About](../src/BlenderWorker/About.md) |
| EnvironmentFactoryService | Environment Python templates (Geometry-Nodes scaffold). | [About](../src/EnvironmentFactoryService/About.md) |
| DepthService | Depth-map estimation Python sidecar (Depth Anything V2 small). | [About](../src/DepthService/About.md) |
| LayerSplitService | RGBA layer splitting Python sidecar. | [About](../src/LayerSplitService/About.md) |
| ParallaxComposer | Node.js + Three.js + headless-gl 2.5D real renderer. | [About](../src/ParallaxComposer/About.md) |
| RiggingService | Skeletal rigging + driver bindings. | [About](../src/RiggingService/About.md) |

---

## Tier 5 â€” Voice & Lipsync

| Service | Role | About |
|---|---|---|
| VoiceService | Voice DNA + provider fan-out (Sarvam + AI4Bharat + Piper-class fallback). | [About](../src/VoiceService/About.md) |
| IndicTtsService | AI4Bharat Indic-Parler-TTS bf16 CUDA sidecar. | [About](../src/IndicTtsService/About.md) |
| LipSyncService | Wav2Lip + viseme path. | [About](../src/LipSyncService/About.md) |
| LipSyncAnimatorService | Phoneme-driven shape-key animation emission. | [About](../src/LipSyncAnimatorService/About.md) |

---

## Tier 6 â€” Audio & Music

| Service | Role | About |
|---|---|---|
| BgmService | BGM placement (Pixabay tracker today; procedural JUCE/SuperCollider stack is Phase D). | [About](../src/BgmService/About.md) |

---

## Tier 7 â€” Validation & Reflection

| Service | Role | About |
|---|---|---|
| ValidationService | Locked 6-scorer suite (Clip / InsightFace / SyncNet / Brisque / Aesthetic / PerceptualHash). | [About](../src/ValidationService/About.md) |

---

## Tier 8 â€” Narrative Support

| Service | Role | About |
|---|---|---|
| TimelineService | Timeline state and beat ledger. | [About](../src/TimelineService/About.md) |
| TranslationService | Cross-nativity translation utility (cultural overlays). | [About](../src/TranslationService/About.md) |
| MotionDirectorService | (Scaffold, intentionally narrow.) | [About](../src/MotionDirectorService/About.md) |

---

## Tier 9 â€” Delivery

| Service | Role | About |
|---|---|---|
| YouTubeService | YouTube publish path. | [About](../src/YouTubeService/About.md) |
| client | Web client. | [About](../src/client/About.md) |
| rcos-client | RCOS-specific client. | [About](../src/rcos-client/About.md) |

---

## Tier 10 â€” Lab & Memory

| Folder | Role | About |
|---|---|---|
| LabService | Cognitive Lab service. | [About](../src/LabService/About.md) |
| CinemaOS | Organisational folder (CinemaOS subdomain skeletons: Ccg, Cpf, Cvs, Eci, Field, Music, Pcr, Reflect, Symbol, World). | [About](../src/CinemaOS/About.md) |
| MyBrotherMemory | AI's session-spanning memory + audit work-register (sole-writer). Holds the 26 TASK_*.md work items + AUDIT_VERDICT_LEDGER_V2.md (formerly `src/AuditProvedNotWorkedYet/` — merged 2026-05-22). | [About](../src/MyBrotherMemory/About.md) |
| MyBrothersRealHelp | Real-help memory ledger (sole-writer). | [About](../src/MyBrothersRealHelp/About.md) |
| CompletedAlready | Ledger of completed work. | [About](../src/CompletedAlready/About.md) |
| CinemaOSResearch | Source research documents (now folded into MyBrotherMemory). | [About](../src/CinemaOSResearch/About.md) |

---

## Service-mesh chokepoints

These are the seven services where the system's truthfulness is enforced. Failure in any one of them is a charter event, not a bug:

1. [ApiGateway](../src/ApiGateway/About.md) â€” only ingress.
2. [NarrativeService](../src/NarrativeService/About.md) â€” the Cinematic Conductor.
3. [OrchestratorService](../src/OrchestratorService/About.md) â€” master Saga + cost sink.
4. [AssetFactoryService](../src/AssetFactoryService/About.md) â€” only asset producer.
5. [ValidationService](../src/ValidationService/About.md) â€” 6-scorer truth-judge.
6. [IntelligenceService](../src/IntelligenceService/About.md) â€” narrative persistence.
7. [BlenderWorker](../src/BlenderWorker/About.md) â€” real render path.

## Schema ownership (ADR-0010 â€” one writer per schema)

| Schema | Sole writer |
|---|---|
| `intel` | [IntelligenceService](../src/IntelligenceService/About.md) |
| `ai` | [AssetIntelligenceService](../src/AssetIntelligenceService/About.md) |
| `style` | [StyleService](../src/StyleService/About.md) |
| `timeline` | [TimelineService](../src/TimelineService/About.md) |

Schemas have **one** writer. No service reaches across to another service's schema. Cross-service reads happen via API contracts.

## How a `CinemaOsRequest` flows the mesh

```
ApiGateway
   â”‚
   â–¼
OrchestratorService  â”€â”€â”€ COST.Bridge â”€â”€â”€â–º CostReceipt ledger
   â”‚
   â–¼
NarrativeService  (Cinematic Conductor)
   â”‚
   â–¼
UPC (in SharedLibrary kernel) â†’ PerformancePlan
   â”‚
   â–¼
â”Œâ”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”
â”‚  fan-out (deterministic):                   â”‚
â”‚  AssetFactoryService  â”€â–º Pae/V1 emission    â”‚
â”‚  CinematicRenderService â”€â–º BlenderWorker    â”‚
â”‚  VoiceService â”€â–º IndicTtsService            â”‚
â”‚  LipSyncAnimatorService                     â”‚
â”‚  EnvironmentFactoryService                  â”‚
â”‚  BgmService                                 â”‚
â””â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”˜
   â”‚
   â–¼
ValidationService  (6-scorer)
   â”‚
   â–¼
Reflective Runtime  (regenerate â‰¤ 3 if needed)
   â”‚
   â–¼
TimelineService â”€â–º YouTubeService (publish)
```

Every arrow above is a signed contract. Every service participates only via its declared `About.md`. There is no side-channel and no shared mutable state outside the schemas above.
