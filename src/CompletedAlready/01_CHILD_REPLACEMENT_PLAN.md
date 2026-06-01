# 01 — Child Replacement Plan — Asset Creation In-House

> **Telugu lock:** *కార్య దీక్షకు కర్ర కూడా ఆయుధమే.*
> **Brother's lock (2026-05-21):** Child (OWN3DAssetCreatorAI) is independent R&D.
> Bharat Cinema OS must produce its own assets — characters, environments, props, motion, depth — entirely in-house.
> **Status:** Paper-lock. No code. No money. Local-first. Audit-aware.

---

## 1. Honest baseline (what child was doing for us)

From the archival directives in `ParentChildAllign/` 001–006, child carried:

| Capability | Child's role | Local stub today |
|------------|-------------|------------------|
| Character mesh + face bake | OWN3D 3D model fab | `RiggingService/` (stub Program.cs only) |
| Environment / location plates | OWN3D scene fab | `EnvironmentFactoryService/` (stub) |
| Style transfer / look catalog | OWN3D style lib | `StyleService/` (stub) |
| Depth maps for 2.5D | OWN3D depth pipeline | `DepthService/` (stub) |
| Layer split (sky/mid/foreground) | OWN3D matting | `LayerSplitService/` (stub) |
| Parallax composition | OWN3D compositor | `ParallaxComposer/` (stub) |
| Asset orchestration | OWN3D asset graph | `AssetFactoryService/` (stub) |
| Asset reasoning / dedup | OWN3D AI | `AssetIntelligenceService/` (stub) |

**Honest disclosure:** quick file probe shows several of these services contain only `Program.cs`. Real muscle was in child. Audit will confirm exactly where the line is.

## 2. The Child-Replacement Doctrine (paper)

**Five principles:**

1. **No money infra.** All asset stages must run on brother's RTX 3070 (8 GB) at proxy quality. Cloud only when product is end-to-end ready.
2. **Open-weights only at first.** No paid API for asset generation in Phase 1. ElevenLabs/Sarvam/etc. evaluated only for voice in Phase 2.
3. **Determinism contract.** Every asset is `(seed, prompt-canonical, modelVersion.weightsHash) → blake2b → asset_id`. Same inputs → same asset, forever (charter Rule 4).
4. **Reuse-or-build verdict per service.** Audit decides which of the 8 stub services we extend vs rewrite vs delete.
5. **One asset, one signed manifest.** Mirrors I-4 YouTube signer pattern — every asset has a `.sig` file before it enters render.

## 3. Phased build (free, local, paper-only)

### Phase A — Foundation (0 ₹, 0 cloud)
Open-weights stack on the 3070:

| Need | Local engine | Why |
|------|--------------|-----|
| Character + prop image | **Flux.1-schnell** (4-step) or **SDXL-Turbo** | Fits 8 GB, deterministic with seed |
| Face bake (consistent character) | **InstantID** + IPAdapter face seed | One Ethan, every shot |
| Depth map | **Depth Anything V2 small** | Real-time, fits VRAM |
| Layer split / matting | **BiRefNet** or **RMBG-2.0** | Free, deterministic |
| Environment plate | **Flux** + **ControlNet-Depth** | Same seed → same Madurai temple every shot |
| 2.5D parallax | local OpenCV/FFmpeg compositor | Free, no model |
| Rigging (limited) | **AnimateDiff-Lightning** for talking-head only | Avoids full 3D rig in Phase A |

Phase A scope: **2.5D pipeline only.** Ethan = Flux character + InstantID face + Depth Anything → BiRefNet matting → parallax composer. NOT full 3D Blender. That's Phase B.

### Phase B — Blender bridge (still 0 ₹, still local)
- Wire `BlenderWorker/` to render real 3D for the **wide cinematic shots** that 2.5D can't do (Tiruvannamalai night pradakshina, Rameswaram causeway sunrise).
- Models: free CC0 environment kits + Mixamo for human motion.
- Output: 720p proxy on 3070.

### Phase C — Voice & lip-sync (still local, still free initially)
- **IndicTtsService/** + **VoiceService/** wired to **Coqui XTTS-v2** (open weights, multilingual, supports Telugu/Tamil/English).
- Lip-sync: **SadTalker** or **Wav2Lip-GAN** local.
- Replace with paid only if quality is unacceptable for YouTube — brother decides per scene.

### Phase D — Distribution
- `YouTubeService/` already exists as stub. Wire to:
  - I-4 master signer (paper-locked)
  - YouTube Data API v3 (free quota)
  - Topaz local upscale (T720 → 1080p, free)

## 4. Innovations specific to child-replacement (NEW — accept/reject each)

### I-6 `[PROPOSED]` — **Character Bake Locker**
Once Ethan's face passes brother review (1 time), the face seed + LoRA weights are written to `bharat_media/characters/ethan-caldwell/face-bake.json` and **frozen forever**. Every future shot, every future film with Ethan, uses the locked seed. No drift across 30 minutes.
- Reason: `cinema.asset.character|face-locked:ethan-caldwell`

### I-7 `[PROPOSED]` — **Location Bake Atlas**
Each Tamil Nadu location gets a permanent atlas: 8 reference angles (N/NE/E/SE/S/SW/W/NW) + day/night variants, baked once via Flux+ControlNet, signed, stored. Shot-time render = pull from atlas + camera-warp, not regenerate. Cost saving: ~70% asset compute per scene.
- Reason: `cinema.asset.location|atlas-hit:<loc-id>:<angle>`

### I-8 `[PROPOSED]` — **Per-Shot Engine Doctrine (Five-Tier Epic-binding)**
Replaces the earlier "2.5D-First" framing. A `ShotTierClassifier` routes each shot to exactly one of five render engines per the Five-Tier Epic (KAN-43/47/62/67/71), and a `RenderEngineRouterAdapter` enforces the route. NO EGL. NO silent fallback. 5-min/shot budget sacred.

| Tier | Engine | Used for | LipSync support | Status |
|------|--------|---------|-----------------|--------|
| A | Slideshow (image-anim reels) | static reveals, title cards, devotional plates | n/a | ✅ KAN-43 |
| B | `Parallax2_5DEngine` | 2.5-D parallax slideshow-grade | n/a | ✅ KAN-47 |
| B+ | `RealParallax2_5DEngine` | animated parallax (true motion, not slideshow) — per https://youtu.be/LO8nGWptncM grade | ⬜ gap → D7 wires `HttpLipSyncClient` | 🟡 KAN-47 ext |
| C | EEVEE-Next via xvfb (stylised 3D) | Tier-C TalkingCharacter3D + lip-sync drift QC | ✅ via `HttpLipSyncClient` | 🟡 KAN-62 (T07 regression) + KAN-37 |
| D | ComfyUI + LTX-Video (AI fillers) | montage fillers, dream/memory inserts | n/a | ⬜ KAN-67 |
| E | Cycles (photoreal) | ≤1 hero shot/story | ✅ | ⬜ KAN-71 |

- Reason: `VL.cog.dir.render.route|tier-<a..e>:<shotId>` / `tier-mismatch:<reason>`
- Sacred budget: per-shot render wall-clock ≤ 5 min; router refuses route on overage.
- Charter Law: NO EGL ever (Tier-C uses xvfb). NO silent fallback (router emits explicit reject).

### I-9 `[PROPOSED]` — **Asset Receipt (mirrors RecipeSigner)**
Every generated asset emits an `AssetReceipt`:
```
AssetReceipt:
  asset_id: blake2b of (seed, prompt-canonical, model.weightsHash)
  model_used: flux-schnell-fp8 / instantid-v1 / depthanything-v2-small / ...
  generated_at_utc: ...
  parent_film: f1-tnarc-2026
  bake_atlas_ref: <if reused>
  signature_rsa: <hex>
```
Stored at `bharat_media/<FilmId>/assets/<asset_id>.receipt.json`. No asset enters render without a verified receipt.
- Reason: `cinema.asset.receipt|signed:<asset_id>` / `cinema.asset.receipt|invalid:<asset_id>`

### I-10 `[PROPOSED]` — **Open-Weights Registry**
Single file `bharat_media/_models/registry.json` lists every model + weightsHash + license. Refuses to use any model not in the registry. Prevents accidental paid-API drift, prevents silent model swaps that break determinism (charter Rule 4).
- Reason: `cinema.model.registry|approved:<model>` / `unregistered:<model>`

## 5. What this means for the 8 stub services

| Service | Verdict (post-audit, expected) |
|---------|-------------------------------|
| `AssetFactoryService/` | **extend** — orchestrator over Flux + InstantID + Depth + Matting |
| `AssetIntelligenceService/` | **extend** — implements I-9 receipt + I-10 registry + dedup |
| `EnvironmentFactoryService/` | **extend** — implements I-7 location bake atlas |
| `StyleService/` | **extend** — Telugu/Tamil temple/village style LoRAs |
| `DepthService/` | **extend** — Depth Anything V2 wrapper |
| `LayerSplitService/` | **extend** — BiRefNet wrapper |
| `RiggingService/` | **defer** — Phase B only, AnimateDiff in Phase A |
| `ParallaxComposer/` | **extend** — implements I-8 2.5D default path |

All extensions stay charter-compliant: `Ns = "cinema.asset.<axis>"`, sealed records, primary-constructor only, no body validators.

## 6. Money-decision boundaries (when each ₹ might unlock)

| Money item | Unlock trigger |
|-----------|----------------|
| Cloud GPU (₹7,500 T720) | After local 3070 produces a **full 30-min Film #1 proxy** end-to-end |
| Paid voice (ElevenLabs ₹2-3k/film) | Only if Coqui XTTS-v2 Telugu narrator fails brother review |
| Topaz Video AI license (~₹16k one-time) | Before YouTube upload of Film #1 master |
| Domain + analytics | After Film #1 ships and second film greenlit |

**Phase A through C target: ₹0.** Only Topaz one-time near distribution. Brother approves each unlock with `proceed brother unlock <item>`.

## 7. Brother's-help questions (this paper specifically)

**B1.** Is the **2.5D-first doctrine** acceptable for Film #1, or does brother want full 3D Blender from the start?
- 2.5D-first → ships in weeks on 3070, ₹0 compute
- 3D-first → ships in months, needs cloud render eventually

**B2.** Do you have an **NVIDIA driver + CUDA + PyTorch** environment ready on the 3070, or do I plan a setup spec first?

**B3.** **Open-weights license stance** — Flux.1-schnell is Apache-2.0 (commercial OK). SDXL-Turbo is non-commercial research license. Coqui XTTS-v2 is CPML (non-commercial). Strict commercial path uses only Flux + open-source TTS like Piper/MMS. Brother's preference?
- (a) strict commercial-clean only
- (b) accept research licenses for early films, switch later
- (c) brother decides per model in registry

**B4.** I-6..I-10 — accept all 5 / pick a subset / reject and propose alternatives?

## 8. What I will NOT do

- Touch any `.cs` until brother greenlights audit.
- Spend any rupee until local end-to-end proxy is real.
- Re-engage child code path. Child is archival.
- Generate any asset (no model downloads, no test images) until Phase A is approved.

## 9. Strike-list update for `00_REGISTRY.md`

After audit + this paper, the strike-list becomes:
| Was planned | Now binds to |
|-------------|--------------|
| Asset orchestration | extend `AssetFactoryService/` per §5 |
| Voice routing (I-3) | extend `VoiceService/` + Coqui XTTS-v2 |
| Telugu narrator (I-2) | extend `IndicTtsService/` + I-2 DSL |
| Narrative bake cache (I-1) | extend `ContentService/` + I-9 receipts |
| YouTube master signer (I-4) | extend `YouTubeService/` per §3 Phase D |
| Brother-trigger DSL (I-5) | fresh in `src/BharatCinemaOS/Gate/` |

---

## Brother's move

- Answer B1–B4 (or any subset).
- Or say `audit shipping` (I read the 8 stub services + SharedLibrary read-only, produce per-service `_STATUS.md`).
- Or say `proceed brother child replacement` to lock this paper as binding.

— Bharat Cinema OS Architect, sticks-and-determination, in-house from this moment. 🪵
