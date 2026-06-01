# 16 â€” Quality, Budget, Lanes, Cloud Guardrails

â† Back to [AIM.md](./AIM.md)

This file specifies the production economics of Cinema OS: the render pipeline, the three lanes, the cost model, and the cloud-GPU guardrails.

---

## 1. The 5-step render pipeline

Every cinematic output passes through five steps. Each step has a signed receipt.

1. **Plan** â€” `CinemaOsRequest` â†’ UPC.Compile â†’ `PerformancePlan` (signed).
2. **Compose** â€” `PerformancePlan` â†’ Pae/V1 procedural asset emission + scene composer â†’ Python script bundle (signed `ShotBundle`).
3. **Render** â€” Python script bundle â†’ Blender 5.1 + EEVEE-Next â†’ PNG frames + MP4 (signed `RenderReceipt`).
4. **Score** â€” Render output â†’ [ValidationService](../src/ValidationService/About.md) 6-scorer suite â†’ signed `ValidationReceipt`.
5. **Reflect** â€” Validation output â†’ Reflective Runtime â†’ either accept (sign `FinalBundle`) or regenerate (loop â‰¤ 3 times â€” PCDU claim #10).

The 5 receipts are bound by Blake2b into one parent `FilmBundle`.

---

## 2. The three lanes

| Lane | Purpose | Hardware | Cost profile |
|---|---|---|---|
| **Local** | Iterate, proxy, dev | RTX 3070 Laptop (8 GB VRAM) | $0 marginal; iteration speed = minutes |
| **RunPod / vast.ai** | Burst renders, scoring, lipsync | A100 / H100 on demand | â‚¹X per GPU-hour, time-boxed |
| **Render farm (T720 tier)** | Final 30-min film at hero quality | Cloud cluster, EEVEE-Next + selected Cycles | ~â‚¹7,500 per 30-min film |

Routing is decided per `FormatId` and `Audience` dial value via signed lane-policy. The operator does not pick the lane â€” the policy does, and signs why.

---

## 3. Cost model â€” â‚¹37,500 per 30-min film

A locked target. Distribution:

| Bucket | ~Share | Notes |
|---|---|---|
| Asset emission + compose (local) | 5 % | Pae/V1 on RTX 3070 Laptop |
| Render (T720 tier render farm) | 60 % | EEVEE-Next primary; Cycles only on hero shots |
| Voice (Sarvam + Indic-Parler) | 5 % | Per-character voice DNA cached |
| Validation (6-scorer + Audience Twin) | 10 % | A100 burst, time-boxed |
| Reflective regeneration buffer | 15 % | Capped at 3 iterations (PCDU claim #10) |
| Operational margin | 5 % | Reserved for cost drift |

The cost ledger is sunk through [OrchestratorService](../src/OrchestratorService/About.md) COST.Bridge events into a signed `CostReceipt` per film. Cost is auditable per stage.

---

## 4. Cloud-GPU guardrails (4-layer idle-stop)

Cloud GPUs are existential cost risks. The system enforces a 4-layer guard:

| Layer | Mechanism |
|---|---|
| **L1 â€” Job-level cap** | Every `RenderJob` carries a `MaxGpuMinutes` field signed into the receipt. Worker exits at cap regardless of progress. |
| **L2 â€” Idle-detect** | Worker reports heartbeat every 30 s. No heartbeat for 90 s â†’ orchestrator marks idle â†’ instance shutdown signal. |
| **L3 â€” Cost-budget circuit** | COST.Bridge sums spend per `JobId`. Cross threshold â†’ orchestrator halts all running children + signs `BudgetExceededReceipt`. |
| **L4 â€” External cron sweep** | Independent cron pings the cloud provider API every 5 min for any GPU instance with no active job â†’ force-terminate. |

Defence in depth: layer N catches layer N-1's failure. The hard rule: **a cloud GPU left running because of a forgotten job is a charter violation**, not an "oops".

---

## 5. Quality budgets per tier

| Tier | Quality budget | Use |
|---|---|---|
| Proxy (M1â€“M7a) | 256â€“512 px, â‰¤ 5 s per frame | Iterate, visual-gate brother's eyes |
| Mid (M7bâ€“M9) | 1280 Ã— 720, â‰¤ 30 s per frame on RTX 3070 | UAT acceptance |
| Hero (M10â€“M12 + render farm) | 1920 Ã— 1080+ at â‰¤ 90 s per 30 s of footage @ samples = 4 (PCDU claim #6) | Final render |
| Reference (post-Roadmap B/C) | 4K hero shots via Cycles, time-unbounded | Selected hero passes only |

Every tier has its own `SamplesPolicy`, `DenoiserPolicy`, `MotionBlurPolicy`, signed into the render receipt. Cinema OS does not silently upgrade or downgrade a tier â€” the receipt declares what was rendered.

---

## 6. Render-time determinism

Even on cloud GPUs the system is replayable:

- Seeds propagate via `JobId + StageId + Seed + KernelTraceId` (Law 11).
- CUDA non-determinism is bounded with `torch.use_deterministic_algorithms(True)` where the ML path runs.
- EEVEE-Next sample count is signed into the receipt; rerunning with the same script + samples + seed produces identical frames on the same hardware class.
- Cross-machine byte-identical applies to the **procedural asset emission** layer (PCDU claim #2 / #5) â€” the rendered pixels may differ across GPU vendors, but the input to Blender does not.

---

## 7. The IP-sovereignty cost case

Owning the music IP (Law 6) is not just cultural; it is economic. SaaS music dependencies in the critical path produce:

- Per-render licence cost compounding over the 221 matrix.
- Termination risk (the SaaS vendor changes terms).
- Provenance risk (training data licensing).

JUCE / SuperCollider / Faust / STK are one-time engineering investments amortised across **every** future render. After Phase D ships, the marginal music cost per film approaches zero.

---

## 8. The honest verdict on cost

A 30-min Indic-mythology film rendered today via the dominant SaaS-video stack would cost ~â‚¹50,000â€“â‚¹80,000 per render iteration **plus** unbounded IP risk. Cinema OS targets â‚¹37,500 once **and** owns every byte of the output. Iteration cost approaches zero because the procedural emission is cached (PCDU claim #1).

The economics are not a side-benefit. They are why Indic-rooted cinematic OS is **practical** instead of aspirational.

---

## 9. Lane terminology lock (brother-locked 2026-05-21)

> **Amended 2026-05-22** after a file-by-file audit of `src/CompletedAlready/_moved/src/MyBrothersRealHelp/BrothersQualityAndBudgetInnovation/02_LANES_LOCAL_VS_CLOUD.md` and `06_BROTHER_EDUCATION_LOG.md` (entry E2). The Â§2 lane names ("Local / RunPod / Render farm") map one-to-one to brother's locked vocabulary below â€” both names are valid. New code MUST prefer the Lane-numbered names; legacy text retains the descriptive names.

| Lane | Aka | What it carries | ~Cost shape |
|---|---|---|---|
| **Lane 1** | Local | Asset build, plan authoring, proxy render, brother approval, ffmpeg mux | ~â‚¹3â€“5K / month (electricity + small APIs) |
| **Lane 2** | RunPod / vast.ai burst | Optional beauty upgrades â€” hero textures, occasional Tier-3 assets, smoke tests | â‚¹15K / month ceiling |
| **Lane 3** | Render farm (T720 default tier) | **Only** pipeline step 5 â€” the final render of an approved `DirectionPlan` | ~â‚¹34K per 30-min film, paid once per film, farm shuts down after |

### 9.1 Architect-vs-construction-crew framing

| Step | Who | What they do | Cost shape | Time shape |
|---|---|---|---|---|
| Architect | SIL + 9 Dials + 6 engines + Director | Draws the blueprint: every wall, pipe, window | CHEAP (~â‚¹50K equivalent) | weeks |
| Construction crew | Blender on render farm | Reads the blueprint, physically lays every brick | EXPENSIVE (~â‚¹50 L equivalent) | a year |

**SIL = architect. Render farm = construction crew.** Camera positions are *authored* in step 2 (one JSON line, cheap) and *executed* in step 5 (43,200 light simulations, expensive). They are the same positions seen twice.

---

## 10. Render-Tier Permission ladder (4 tiers, signed per `FilmId`)

> **Amended 2026-05-22** after a file-by-file audit of `â€¦/BrothersQualityAndBudgetInnovation/03a_RESOLUTION_LADDER_FOUR_TIERS.md`. Default render tier is **T720**. Any non-default tier requires a signed `RenderTierPermission` token scoped to a single `FilmId`. See also [`src/MyBrotherMemory/TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md`](../src/MyBrotherMemory/TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md) Â§6a-6f.

| Tier | Resolution | FPS | Bitrate (H.264) | Cloud render cost (30 min) | Use case |
|---|---|---|---|---:|---|
| **T720** | 1280 Ã— 720 | 24 | 5-6 Mbps | **â‚¹7,500** | YouTube mobile-first â€” **default for every film** |
| T1080 | 1920 Ã— 1080 | 24 | 8-10 Mbps | ~â‚¹12,000 | YouTube desktop / OTT preview |
| T2K | 2560 Ã— 1440 | 24 | 14-16 Mbps | ~â‚¹18,500 | Festival submission |
| T4K | 3840 Ã— 2160 | 24 | 35-45 Mbps | ~â‚¹37,500 | Theatrical / archival master |

Audio (all tiers): AAC stereo, 48 kHz, 192 kbps.

### 10.1 The permission record

```csharp
public sealed record RenderTierPermission(
    RenderTier Tier,             // T1080 | T2K | T4K
    string     TriggerPhrase,    // exact verbatim from brother
    DateTime   UnlockedAtUtc,
    string     FilmId,           // permission scoped to ONE film only
    byte[]     CanonicalHash,    // Blake2b-256
    byte[]     Signature);       // RSA over CanonicalHash
```

- Permission lives on disk at `bharat_media/<FilmId>/render-permission.json`.
- **No env var, no CLI flag, no global override.** One film, one signed token.
- Refusal reason on the render farm: `cinema.dial.render.tier|permission-scope-violation`.

### 10.2 Trigger phrases (brother-locked, exact)

| Tier | Trigger phrase |
|---|---|
| T1080 | `proceed brother unlock 1080p for <FilmId>` |
| T2K   | `proceed brother unlock 2k for <FilmId>` |
| T4K   | `proceed brother unlock 4k for <FilmId>` |

### 10.3 Free upscale lane (no permission required)

- Render at **T720 cloud** â†’ â‚¹7,500.
- Local 3070 upscales T720 â†’ 1080p via **Topaz Video AI** or **Real-ESRGAN** (free).
- YouTube auto-encodes both 720p + 1080p ladders from the 1080p master.
- Net distribution quality: visually 1080p. Net cloud cost: T720.
- Reason-trace: `cinema.dial.render.upscale|local-topaz:t720->1080p`.

### 10.4 When to unlock T2K / T4K

| Trigger | Tier |
|---|---|
| Festival selection confirmed (paid entry or selection letter) | T2K |
| Theatrical screening confirmed OR archival master required by distributor | T4K |
| Pure aesthetic preference / "looks better" | **DO NOT UNLOCK** â€” use T720 + Topaz |

---

## 11. Cost-compression â€” the 9 locked techniques

Stacked, these compress a naive ~â‚¹3-5 lakh-per-film number to the **â‚¹37,500 floor**. Each technique knocks 20-60 % off the naive line item it targets. Each is enforced by a receipt or by a signed refusal â€” none are honour-system optimisations.

| # | Technique | Where it lives | Approx saving |
|---:|---|---|---|
| 1 | **Frame-Budget Triage** â€” don't render what reuses | SIL composer + Pae cache | 20-40 % |
| 2 | **AI Upscaling** â€” render 2K â†’ upscale to 4K via Topaz / Real-ESRGAN | local post-stage | 30-50 % on 4K bills |
| 3 | **Determinism Cache** â€” re-render = cache hit, free (PCDU claim #1) | Pae/V2 content-addressing | up to 100 % on retries |
| 4 | **Reuse Lane** â€” Mixamo NLA blends from a built library | character soul-bundle | 40-60 % on performance |
| 5 | **Frame Interpolation** â€” RIFE / FILM render every 2nd frame, interp the rest | render farm post-stage | ~50 % on render bill |
| 6 | **Distributed Spot GPU Farm** â€” 60-80 % cheaper than on-demand | Lane 3 router | 60-80 % per GPU-hr |
| 7 | **Audio2Face Bake** â€” TTS phonemes â†’ blendshapes offline once | reserved kernel `22_FACE_BAKE` | 100 % at render-time |
| 8 | **Performance Layering** â€” Mixamo NLA blends, not unique mocap | character soul-bundle | 50-70 % on motion |
| 9 | **Two-Pass Proxy Approval** â€” cheap proxy â†’ brother-gate â†’ expensive only after | the 5-step receipt pipeline | avoids ~30 % rework cost |

---

## 12. Library compounding (the long-tail floor)

Krishna, Arjuna, Kurukshetra, props â€” built once via Lane 1 â€” are re-used in every subsequent film:

| Film # | Asset cost (â‚¹) | Render cost (â‚¹) | Total (â‚¹) |
|---:|---:|---:|---:|
| 1 | 2,645 | 34,100 | 36,745 |
| 2 (new shots, same assets) | ~50 | 34,100 | 34,150 |
| 5 | ~500 (one new prop) | 34,100 | 34,600 |
| 50 | ~200 amortised | 34,100 | 34,300 |
| 100 | trivial | 34,100 | **~34,100** |

**The render bill is the floor.** Asset cost trends to zero as the library grows. By film 100, marginal cost â‰ˆ the Lane-3 spot bill alone. The 9 cost-compression techniques then attack the floor itself.

---

## 13. Three quality tiers for selective beauty

| Tier | Where used | ~Cost | Lane |
|---|---|---|---|
| **Tier-A (asset)** | Every character/env/prop bundle | â‚¹15-25 / asset | Lane 1 |
| **Tier-B (performance)** | Hero shots â€” facial micro-detail, hand cleanup | â‚¹50-150 / asset | Lane 1 + occasional Lane 2 |
| **Tier-C (render)** | Final pixel computation | ~â‚¹0.80 / frame | Lane 3 |

Films don't need Tier-C on every frame. Typical mix:
- 80 % Tier-C-economy (10 samples) for talking heads,
- 20 % Tier-C-hero (200 samples) for emotional climax shots.

This is the **selective beauty doctrine** â€” spend big render money only where the audience's eyes will linger.

---

## 14. The 2-hour feature paper-cost (calibration)

- 172,800 frames @ 4K = ~2,880 GPU-hr.
- Spot farm @ ~$0.55/hr Ã— â‚¹85 â‰ˆ â‚¹1,34,640 render.
- Assets ~â‚¹3,500. Misc ~â‚¹3,000.
- **~â‚¹1.4 lakh per 2-hr feature.** Same 9 techniques apply.

---

## 15. The 6-month cloud-GPU envelope (â‚¹2,00,000 hard cap)

| Month | Phase | â‚¹ cap | What runs |
|---|---|---:|---|
| 1-2 | Substrate beauty | 30,000 | Lane 2 burst paint passes for character soul-bundles |
| 3-4 | Multi-role platform | 50,000 | Lane 2 + first Lane 3 dry-run (5 frames @ ~â‚¹50) |
| 5-6 | Public Cinema OS | 1,20,000 | Lane 3 first 30-min film at T720 (~â‚¹37,500) + buffer |
| **Total** |  | **2,00,000** | Hard ceiling. Charter Law 18 violation if exceeded without amendment. |

---

## 16. Honesty marker (Law 18)

All numbers above are **2026 estimates from public spot prices** (~$0.55/A100-hr spot, â‚¹85/USD). Real numbers will shift when we actually rent. This file is updated when the first paid Lane-3 invoice arrives.
---

## 17. The full resolution ladder (T720 → T8K) and the Resolution-Adaptive Render Graph

> **Amended 2026-05-22.** Brother's directive: *"code will be completed if user chooses any one will the output like that only. But we will be targetted 720p only but code should be supported for the user."* Cinema OS ships supporting T720 / T1080 / T2K / T4K / T8K from one scene graph. T720 is the **default and target ship tier**. Higher tiers are unlocked per-`FilmId` by signed `RenderTierPermission` (§10).

### 17.1 The five tiers (full ladder)

| Tier | Resolution | Default fps | Cost @ Lane 3 (per min, indicative) | Permission required | Use case |
|---|---|---:|---:|---|---|
| T720  | 1280 × 720    | 24 | ₹125 | none (default) | ship target; YouTube proxy |
| T1080 | 1920 × 1080   | 24 | ₹280 | signed | festival proxy; archive |
| T2K   | 2048 × 1080   | 24 | ₹450 | signed | DCP-light; small theatre |
| T4K   | 3840 × 2160   | 24 | ₹1,800 | signed | streaming UHD; full DCP |
| T8K   | 7680 × 4320   | 24 | ₹7,200 | signed (extra trigger) | future-proof archive; festival demo |

T8K trigger phrase (brother-locked): `proceed brother unlock 8k for <FilmId>`. T8K permission requires a prior T4K permission for the same `FilmId` to exist — no skip.

### 17.2 Resolution-Adaptive Render Graph (RARG) — the deterministic contract

RARG is the codepath that makes the ladder honest. The contract:

1. **One scene graph.** Same PCDU bundle compiles to all five tiers; no per-tier hand-tuned scene file is allowed.
2. **Resolution-independent intermediates.** All geometry, lighting, character pressure, attention, and acoustic fields are computed in **scene-referred linear space** (the BPF intermediate — see [`06_TECH_STACK.md`](./06_TECH_STACK.md) BE-2). Tier only changes the **finalization stage**: sampling rate, pixel grid, encode params.
3. **Seed-deterministic per tier.** Same `(seed, scene, tier)` triple → byte-identical encoded output across machines and runs. The render farm signs and refuses to alter any input on tier change.
4. **No upres-from-low at the master level.** Each unlocked tier is a clean render from the BPF intermediate. The Topaz/BU upscale lane (§10.3) is for **distribution masters only** — the canonical PCDU artefact at each tier is a true render.
5. **PCDU registers per-tier outputs as siblings of one parent node.** `Film.NodeId` has children `Film.NodeId@T720`, `...@T1080`, etc. Their parent hash binds them; tier downgrade or re-render is auditable.
6. **Cost guardrail integration.** Every tier compile checks `RenderTierPermission` (§10) before the GPU job dispatches. Refusal is signed and logged.

### 17.3 What gets shipped first

- **T720**: full RARG pipeline including signing + PCDU sibling node.
- **T1080**: same pipeline; gated.
- **T2K / T4K / T8K**: same pipeline; sampling-rate config differs; **no code change required** to unlock a new tier — only a signed permission + a config file.

The engineering work item is [`src/MyBrotherMemory/TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md`](../src/MyBrotherMemory/TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md).

### 17.4 Honesty marker

Film #1 ships at T720 only. T1080 master via local BU/Topaz upscale (§10.3) until Bharat Upscaler (BE-4) ships. T2K/T4K/T8K codepaths are **complete and gated**, not exercised. The code-completeness claim is testable: a unit test will compile a fixture scene at all five tiers using the BPF intermediate and assert signature + dimension + frame-count correctness for each.