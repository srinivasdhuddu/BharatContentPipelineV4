# TASK — Quality, Budget, Lanes, Cloud-GPU Guardrails

| Field | Value |
|---|---|
| AIM ref | [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) |
| Where | `OrchestratorService/COST.Bridge`, `SharedLibrary.Telemetry`, new `Runtime.Lane.V1` policy module |
| Phase | ongoing (extends Stream 11) |
| % complete | **~20 %** (Hangfire/OpenTelemetry/Prometheus/Grafana wired; COST.Bridge sink exists; **none** of the 5-step receipt chain, 3-lane policy, 4-layer idle-stop, or quality-tier policy is shipped) |
| Verdict | **NOT ACHIEVED** (one-paragraph mention in Stream 11 does not honour this AIM file) |

## Brother's challenge addressed

This file exists because brother asked: **"where budget discussions?"** The answer was: missing. This task fixes that.

## 1. The 5-step receipt-bound render pipeline

Every cinematic output passes through five steps. **Each step has a signed receipt**, and the 5 receipts bind by Blake2b into one parent `FilmBundle`.

| # | Step | Input | Output | Receipt |
|---|---|---|---|---|
| 1 | **Plan** | `CinemaOsRequest` | `PerformancePlan` (UPC.Compile) | `PerformancePlanReceipt` |
| 2 | **Compose** | `PerformancePlan` | Python script bundle via Pae/V1 + scene composer | `ShotBundle` |
| 3 | **Render** | Python script bundle | PNG frames + MP4 via Blender 5.1 + EEVEE-Next | `RenderReceipt` |
| 4 | **Score** | Render output | 6-scorer validation | `ValidationReceipt` |
| 5 | **Reflect** | Validation output | accept (sign `FinalBundle`) or regenerate (loop ≤ 3 — PCDU claim #10) | `ReflectionReceipt` |

## 2. The three lanes (cost-routing policy)

| Lane | Purpose | Hardware | Cost profile |
|---|---|---|---|
| **Local** | Iterate, proxy, dev | RTX 3070 Laptop (8 GB VRAM) | $0 marginal; iteration in minutes |
| **RunPod / vast.ai** | Burst renders, scoring, lipsync | A100 / H100 on demand | ₹X per GPU-hour, time-boxed |
| **Render farm (T720 tier)** | Final 30-min film at hero quality | Cloud cluster, EEVEE-Next + selected Cycles | ~₹7,500 per 30-min film |

Routing is decided per `(FormatId, Audience)` dial values via **signed lane-policy**. The operator does not pick the lane — the policy does, and signs why.

## 3. The locked cost target — ₹37,500 per 30-min film

| Bucket | ~Share | Notes |
|---|---|---|
| Asset emission + compose (local) | 5 % | Pae/V1 on RTX 3070 Laptop |
| Render (T720 tier render farm) | 60 % | EEVEE-Next primary; Cycles only on hero shots |
| Voice (Sarvam + Indic-Parler) | 5 % | Per-character voice DNA cached |
| Validation (6-scorer + Audience Twin) | 10 % | A100 burst, time-boxed |
| Reflective regeneration buffer | 15 % | Capped at 3 iterations (PCDU claim #10) |
| Operational margin | 5 % | Reserved for cost drift |

The cost ledger sinks through `OrchestratorService.COST.Bridge` into a signed `CostReceipt` **per film, per stage**. Cost is auditable.

## 4. The 4-layer cloud-GPU idle-stop

Cloud GPUs are existential cost risks. The system enforces defence in depth:

| Layer | Mechanism |
|---|---|
| **L1 — Job-level cap** | Every `RenderJob` carries `MaxGpuMinutes` signed into the receipt. Worker exits at cap regardless of progress. |
| **L2 — Idle-detect** | Worker reports heartbeat every 30 s. No heartbeat for 90 s → orchestrator marks idle → instance shutdown signal. |
| **L3 — Cost-budget circuit** | COST.Bridge sums spend per `JobId`. Cross threshold → orchestrator halts all running children + signs `BudgetExceededReceipt`. |
| **L4 — External cron sweep** | Independent cron pings cloud provider API every 5 min for any GPU instance with no active job → force-terminate. |

**Charter rule:** a cloud GPU left running because of a forgotten job is a **charter violation**, not an "oops".

## 5. Quality budgets per tier

| Tier | Quality budget | Use |
|---|---|---|
| Proxy (M1-M7a) | 256-512 px, ≤ 5 s per frame | Iterate, visual-gate brother's eyes |
| Mid (M7b-M9) | 1280 × 720, ≤ 30 s per frame on RTX 3070 | UAT acceptance |
| Hero (M10-M12 + render farm) | 1920 × 1080+ at ≤ 90 s per 30 s footage @ samples=4 (PCDU claim #6) | Final render |
| Reference (post-Roadmap B/C) | 4K hero shots via Cycles, time-unbounded | Selected hero passes only |

Every tier has its own `SamplesPolicy`, `DenoiserPolicy`, `MotionBlurPolicy` **signed into the render receipt**. Cinema OS does not silently upgrade or downgrade a tier — the receipt declares what was rendered.

## 6. Render-time determinism on cloud GPUs

- Seeds propagate via `JobId + StageId + Seed + KernelTraceId` (Law 11).
- CUDA non-determinism bounded with `torch.use_deterministic_algorithms(True)`.
- EEVEE-Next sample count signed into receipt; same script + samples + seed → identical frames on same hardware class.
- Cross-machine byte-identity applies to the **procedural-emission layer** (PCDU claim #2 / #5). Pixel output may differ across GPU vendors; the input to Blender does not.

## 6a. Render-Tier Permission ladder (4 tiers, signed per FilmId)

**Locked 2026-05-21.** The render farm refuses any non-default tier without a signed `RenderTierPermission` token for that exact `FilmId`.

| Tier | Resolution | FPS | Bitrate | Cloud cost (30 min) | Default for |
|---|---|---|---|---:|---|
| **T720** | 1280×720 | 24 | 5-6 Mbps | **₹7,500** | YouTube mobile-first — **every film** |
| T1080 | 1920×1080 | 24 | 8-10 Mbps | ~₹12,000 | YouTube desktop / OTT preview |
| T2K | 2560×1440 | 24 | 14-16 Mbps | ~₹18,500 | Festival submission |
| T4K | 3840×2160 | 24 | 35-45 Mbps | ~₹37,500 | Theatrical / archival master |

Audio (all tiers): AAC stereo, 48 kHz, 192 kbps.

### Permission record (sealed, signed, per-film-scoped)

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
- Refusal reason: `cinema.dial.render.tier|permission-scope-violation`.
- Reason-trace on success: `cinema.dial.render.tier|unlocked:<tier>:<filmId>`.

### Trigger phrases (brother-locked, exact)

| Tier | Trigger phrase |
|---|---|
| T1080 | `proceed brother unlock 1080p for <FilmId>` |
| T2K   | `proceed brother unlock 2k for <FilmId>` |
| T4K   | `proceed brother unlock 4k for <FilmId>` |

### Free upscale lane (no permission required)

- Render at **T720 cloud** → ₹7,500.
- Local 3070 upscales T720 → 1080p via **Topaz Video AI** or **Real-ESRGAN** (free).
- YouTube auto-encodes both 720p + 1080p ladders from the 1080p master.
- Net distribution quality: visually 1080p. Net cloud cost: T720.
- Reason-trace: `cinema.dial.render.upscale|local-topaz:t720->1080p`.

### When to unlock T2K / T4K

| Trigger | Tier |
|---|---|
| Festival selection confirmed (paid entry or letter) | T2K |
| Theatrical screening confirmed OR archival master required by distributor | T4K |
| Pure aesthetic preference / "looks better" | **DO NOT UNLOCK** — use T720 + Topaz |

## 6b. Cost-compression — the 9 locked techniques

Stacked, these compress a naive ₹3-5 lakh-per-film number to the **₹37,500 floor**. Each technique knocks 20-60 % off naive cost.

| # | Technique | Where it lives | Approx saving |
|---:|---|---|---|
| 1 | **Frame-Budget Triage** — don't render what reuses | SIL composer + Pae cache | 20-40 % |
| 2 | **AI Upscaling** — render 2K → upscale to 4K via Topaz / Real-ESRGAN | local post-stage | 30-50 % on 4K bills |
| 3 | **Determinism Cache** — re-render = cache hit, free (PCDU claim #1) | Pae/V2 content-addressing | up to 100 % on retries |
| 4 | **Reuse Lane** — Mixamo NLA blends from a built library, not unique mocap | character soul-bundle | 40-60 % on performance |
| 5 | **Frame Interpolation** — RIFE / FILM render every 2nd frame, interp the rest | render farm post-stage | ~50 % on render bill |
| 6 | **Distributed Spot GPU Farm** — 60-80 % cheaper than on-demand | Lane 3 router | 60-80 % per GPU-hr |
| 7 | **Audio2Face Bake** — TTS phonemes → blendshapes offline once | reserved kernel `22_FACE_BAKE` | 100 % at render-time |
| 8 | **Performance Layering** — Mixamo NLA blends, not unique mocap | character soul-bundle | 50-70 % on motion |
| 9 | **Two-Pass Proxy Approval** — cheap proxy → brother-gate → expensive only after | the 5-step receipt pipeline | avoids ~30 % rework cost |

Each technique is enforced by a signed receipt or signed refusal. None of them are honour-system optimisations.

## 6c. Library compounding economics (the long-tail floor)

Assets (Krishna, Arjuna, Kurukshetra, props) are built once via Lane 1 and re-used across every subsequent film:

| Film # | Asset cost (₹) | Render cost (₹) | Total (₹) |
|---:|---:|---:|---:|
| 1 | 2,645 | 34,100 | 36,745 |
| 2 (new shots, same assets) | ~50 | 34,100 | 34,150 |
| 5 | ~500 (one new prop) | 34,100 | 34,600 |
| 50 | ~200 amortised | 34,100 | 34,300 |
| 100 | trivial | 34,100 | **~34,100** |

**The render bill is the floor.** Asset cost trends to zero as the library grows. By film 100, marginal cost ≈ Lane-3 spot bill alone. The 9 cost-compression techniques attack the floor itself.

## 6d. Three quality tiers for selective beauty

| Tier | Where used | ~Cost | Lane |
|---|---|---|---|
| **Tier-A (asset)** | Every character/env/prop bundle | ₹15-25 / asset | Lane 1 |
| **Tier-B (performance)** | Hero shots — facial micro-detail, hand cleanup | ₹50-150 / asset | Lane 1 + occasional Lane 2 |
| **Tier-C (render)** | Final pixel computation | ~₹0.80 / frame | Lane 3 |

Films don't need Tier-C on every frame. Typical mix:
- 80 % Tier-C-economy (10 samples) for talking heads,
- 20 % Tier-C-hero (200 samples) for emotional climax shots.

This is the **selective beauty doctrine** — spend big render money only where the audience's eyes linger.

## 6e. The 2-hour feature paper-cost

For calibration only:
- 172,800 frames @ 4K = ~2,880 GPU-hr.
- Spot farm @ ~$0.55/hr × ₹85 ≈ ₹1,34,640 render.
- Assets ~₹3,500. Misc ~₹3,000.
- **~₹1.4 lakh per 2-hr feature.** Same 9 techniques apply.

## 6f. The 6-month cloud-GPU envelope (₹2,00,000 cap)

From `006_BEAUTY_VISION_AND_CLOUD_GPU_PLAN.md` (now folded in):

| Month | Phase | ₹ cap | What runs |
|---|---|---:|---|
| 1-2 | Substrate beauty | 30,000 | Lane 2 burst paint passes for character soul-bundles |
| 3-4 | Multi-role platform | 50,000 | Lane 2 + first Lane 3 dry-run (5 frames @ ~₹50) |
| 5-6 | Public Cinema OS | 1,20,000 | Lane 3 first 30-min film at T720 (~₹37,500) + buffer |
| **Total** |  | **2,00,000** | Hard ceiling. Charter Law 18 violation if exceeded without amendment. |

## 7. The IP-sovereignty cost case (Charter Law 6)

SaaS music in critical path produces compounding per-render cost, termination risk, and provenance risk. JUCE / SuperCollider / Faust / STK are a **one-time engineering investment** amortised across every future render. After Stream 6 ships, marginal music cost per film approaches zero.

## Acceptance criteria

- `Runtime.Lane.V1.LanePolicy.Resolve(CinemaOsRequest) → LaneDecision` pure-static + signed.
- All 5 receipts (`PerformancePlanReceipt`, `ShotBundle`, `RenderReceipt`, `ValidationReceipt`, `ReflectionReceipt`) bound by Blake2b into `FilmBundle`.
- `MaxGpuMinutes` is a typed field on every `RenderJob` signature graph.
- COST.Bridge writes per-`(film_id, stage, lane)` `CostReceipt` row.
- All 4 idle-stop layers implemented + tested with synthetic failure injection.
- Per-tier `SamplesPolicy` / `DenoiserPolicy` / `MotionBlurPolicy` signed into `RenderReceipt`.
- **`Runtime.Render.V1.RenderTierPermission` sealed record + signer; render farm refuses non-T720 jobs without permission token for matching `FilmId`.**
- **All 9 cost-compression techniques wired with a receipt-or-refusal contract (no honour-system optimisations).**
- **Tier-A / Tier-B / Tier-C quality budget signed into `RenderReceipt` per-shot, not per-film.**
- Reason-trace namespaces: `ops.lane.policy`, `ops.cost.bridge`, `ops.guardrail.l1..l4`, `ops.quality.tier`, `cinema.dial.render.tier`, `cinema.dial.render.upscale`, `ops.cost.compression.<technique>`.

## Falsifying gates

- **Idle-stop L2 gate** — kill the heartbeat for 90 s on a sandbox worker → orchestrator emits shutdown signal + signs the abort receipt.
- **Cost-circuit L3 gate** — synthetic over-spend → all running children halted + `BudgetExceededReceipt` signed.
- **Cost target gate** — synthetic full-render cost projection ≤ ₹37,500 for a 30-min film across the locked bucket distribution.
- **Tier-policy gate** — a tier upgrade attempt without an operator-signed amendment is **refused**, not silently honoured.
- **Tier-permission gate** — render farm receives a T1080 job with **no** `RenderTierPermission` token (or token scoped to a different `FilmId`) → job is refused; refusal is signed; reason-trace is `cinema.dial.render.tier|permission-scope-violation`.
- **Trigger-phrase gate** — `RenderTierPermission` whose `TriggerPhrase` does not match the locked verbatim form is refused at signing time, not at execution time.
- **Topaz-upscale-determinism gate** — T720 → 1080p Topaz pass run twice on the same source produces byte-identical output frames (sample N = 5 frames).
- **Library-compounding gate** — render film #2 reusing every asset from film #1 → asset cost in `CostReceipt` is ≤ ₹500; if higher, the cache layer is mis-wired.

## Honest verdict on cost

> A 30-min Indic-mythology film via the dominant SaaS-video stack: ~₹50,000-₹80,000 per render iteration **plus** unbounded IP risk. Cinema OS targets ₹37,500 **once** and owns every byte of the output. Iteration cost approaches zero because procedural emission is cached (PCDU claim #1). The economics are not a side-benefit — they are **why Indic-rooted cinematic OS is practical instead of aspirational**.
