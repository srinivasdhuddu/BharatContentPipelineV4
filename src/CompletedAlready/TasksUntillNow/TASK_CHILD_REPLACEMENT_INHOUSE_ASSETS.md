# TASK — Child Replacement · In-house Asset Stack (paper → real)

| Field | Value |
|---|---|
| Source MD | `_moved/src/CompletedAlready/01_CHILD_REPLACEMENT_PLAN.md` (deleted by this audit; content preserved here) |
| Related streams | 10 (Asset V2 / PCDU) + 4 (Environment) + 3 (Performance) |
| Where | `AssetFactoryService/`, `EnvironmentFactoryService/`, `DepthService/`, `LayerSplitService/`, `RiggingService/`, `ParallaxComposer/`, `IndicTtsService/`, `VoiceService/`, `LipSyncService/`, `BlenderWorker/` |
| Phase | C (Phase A 2.5D), Phase B (Blender wide shots), Phase C (local voice) |
| % complete | **0 %** (paper-lock — no code; stub `Program.cs` only in the stub services) |
| Verdict | **NOT ACHIEVED** |

## What the source MD said

Brother's lock (2026-05-21): **complete the local product first using what already ships in this workspace. No money-involved infra (cloud GPU, render farm, paid voice APIs) until the local product is end-to-end ready and Film #1 paper-locked.**

Child (`OWN3DAssetCreatorAI`) is independent R&D. Bharat Cinema OS must produce **its own assets** — characters, environments, props, motion, depth — **entirely in-house**, on brother's RTX 3070 (8 GB) at proxy quality.

### Five doctrine principles

1. **No money infra.** Local-first on 3070, proxy quality.
2. **Open-weights only at first.** No paid asset-gen API in Phase 1. Voice APIs evaluated only in Phase 2.
3. **Determinism contract.** `(seed, prompt-canonical, modelVersion.weightsHash) → blake2b → asset_id`. Same inputs → same asset, forever (Charter Law 4).
4. **Reuse-or-build verdict per service.** Stub services audited per file — extend vs rewrite vs delete.
5. **One asset, one signed manifest** — mirrors I-4 YouTube signer pattern. Every asset has `.sig` before render.

### Phase A — Foundation (0 ₹, 0 cloud, 2.5D only)

| Need | Local engine | Why |
|---|---|---|
| Character + prop image | Flux.1-schnell (4-step) **or** SDXL-Turbo | Fits 8 GB, deterministic with seed |
| Face bake (consistent character) | InstantID + IPAdapter face seed | One Ethan, every shot |
| Depth map | Depth Anything V2 small | Real-time, fits VRAM |
| Layer split / matting | BiRefNet **or** RMBG-2.0 | Free, deterministic |
| Environment plate | Flux + ControlNet-Depth | Same seed → same temple every shot |
| 2.5D parallax | local OpenCV/FFmpeg compositor | Free, no model |
| Rigging (limited) | AnimateDiff-Lightning for talking-head only | Avoids full 3D rig in Phase A |

Phase A scope: **2.5D pipeline only.** Ethan = Flux character + InstantID face + Depth Anything → BiRefNet matting → parallax composer. NOT full 3D Blender. That's Phase B.

### Phase B — Blender bridge (still 0 ₹, still local)

- Wire `BlenderWorker/` to render real 3D for **wide cinematic shots** that 2.5D can't do (Tiruvannamalai night pradakshina, Rameswaram causeway sunrise).
- Models: free CC0 environment kits + Mixamo for human motion.
- Output: 720p proxy on 3070.

### Phase C — Voice & lip-sync (still local, still free initially)

- `IndicTtsService/` + `VoiceService/` wired to **Coqui XTTS-v2** (open weights, multilingual, Telugu / Tamil / English).
- `LipSyncService/` + `LipSyncAnimatorService/` driven by viseme map from Stream 3.

## What code shows today

- The 8 stub services (`AssetFactoryService` Services-folder shipping, others stub `Program.cs` only).
- Zero of Flux / SDXL-Turbo / InstantID / Depth Anything V2 / BiRefNet / RMBG / AnimateDiff-Lightning / Coqui XTTS-v2 are integrated.
- `ParallaxComposer/` is a Node.js sidecar stub.

## Acceptance criteria

### Phase A gates
- One deterministic Ethan portrait emitted from Flux/SDXL-Turbo via signed `AssetRequest`.
- Same `(seed, prompt-canonical, modelVersion.weightsHash)` → identical Blake2b → identical `asset_id`.
- InstantID face-bake reproduces consistent identity across 3 different prompts.
- Depth Anything V2 + BiRefNet emit signed depth + matte tiles.
- 2.5D parallax composer assembles a 5-second proxy shot with frame-Blake2b stable across two runs.
- Signed `AssetManifest` per asset (verifiable with RSA fixture triple).

### Phase B gate
- BlenderWorker renders one wide CC0 environment shot at 720p, frame-Blake2b stable.

### Phase C gate
- Coqui XTTS-v2 emits one Telugu line + one English line; both round-trip through `IndicTtsService/VoiceService` with signed `VoiceDna` receipt.
- LipSync map applied to a placeholder face → viseme-schedule matches phoneme sequence deterministically.

### Charter
- Charter Law 6 honoured (no SaaS in critical path during Phase A/B).
- Charter Law 15 honoured (no code-files deleted; stub services extended or rewritten in-place).

## Notes / disclosure

- Source MD also referenced `ParentChildAllign/` archival directives 001–006 — these are kept under `_moved/` and listed in the ledger; they capture how child was overreaching into the parent, the salvage diff, antaranga handover, patent handover, quarantine complete, and the beauty-vision / cloud-GPU paper-plan that is **explicitly out-of-scope until Phase A/B/C ship locally**.
