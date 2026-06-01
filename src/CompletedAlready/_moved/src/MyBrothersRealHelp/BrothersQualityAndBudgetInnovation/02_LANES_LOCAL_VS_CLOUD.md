# 02 — Compute Lanes (Local vs Cloud) — Routing Lock

> **Status:** LOCKED 2026-05-21.
> **Companion:** `01_PIPELINE_FIVE_STEPS.md` (the steps); this file (where each step runs).

---

## The three lanes

### LANE 1 — Local, always-on default
- Hardware: brother's RTX 3070 8 GB + CPU + Blender 5.1 + Docker stack.
- Paid pieces: HF Inference (serverless) + Azure (gpt-image-1.5, gpt-5.2-chat). Pennies each.
- Cost shape: **~₹3–5K/month** at validation pace, ~₹6–12K/month at production POC pace.
- Used for: pipeline steps 1, 2, 3, 4, 6 (assets, plan authoring, proxy render, approval, mux).

### LANE 2 — Cloud A100 burst, on-demand
- Hardware: RunPod Secure Cloud A100 80 GB (preferred) or Lambda On-Demand.
- Billing: per-minute, ~$1.89/hr, persistent volume ~$10/month.
- Cost shape: **₹15K/month ceiling** at ~3 hr/day average. ₹90K over 6 months.
- Used for: hero texture quality upgrades (SDXL-XL + ControlNet-XL), occasional Tier-3 asset rendering, smoke tests for step 5.
- **NOT for**: anything that fits in 8 GB on 3070 (wasteful).

### LANE 3 — Render farm, film ship time
- Hardware: ~10× spot A100 80 GB in parallel (RunPod Community / Vast.ai resumable batch).
- Billing: per-second spot, ~$0.80–1.20/hr × 10 GPUs.
- Cost shape: **~₹34K per 30-min hero film**, ~₹1.3 L per 2-hr film.
- Used for: pipeline step 5 only — the final 4K render of an approved DirectionPlan.
- Triggered: only after brother approves the proxy.

---

## Lane-routing decision matrix (LOCK)

```
            ┌─────────────────────────────────────────┐
            │  Is the workload                         │
            │    • >8 GB VRAM, OR                      │
            │    • >5 min on 3070, OR                  │
            │    • 4K resolution, OR                   │
            │    • Cycles path-tracing, OR             │
            │    • >500 frames batch?                  │
            └─────────────────────────────────────────┘
                  │ NO                       │ YES
                  ▼                          ▼
            ┌───────────┐         ┌──────────────────────┐
            │  LANE 1   │         │ Is this the FINAL    │
            │  local    │         │ render of an         │
            │  ₹0/job   │         │ approved plan        │
            └───────────┘         │ (step 5)?            │
                                  └──────────────────────┘
                                       │ NO       │ YES
                                       ▼          ▼
                                 ┌─────────┐ ┌──────────┐
                                 │ LANE 2  │ │ LANE 3   │
                                 │ A100    │ │ farm     │
                                 │ burst   │ │ ₹34K/film│
                                 └─────────┘ └──────────┘
```

---

## What lives in which lane — full table

| Pipeline stage | Lane | Why |
|----------------|------|-----|
| Text → reference PNG (Azure) | Lane 1 | Cheap API |
| Hunyuan3D-Shape on 3070 | Lane 1 | Fits 8 GB |
| Hunyuan-Paint via HF Inference | Lane 1 | Cloud API, per-call cheap |
| UniRig / Auto-Rig Pro | Lane 1 | Local CPU+GPU |
| SDXL-Turbo refine | Lane 1 | Fits 8 GB |
| Mixamo retarget | Lane 1 | Local CPU |
| Asset verification render (1080p still) | Lane 1 | Single frame, trivial |
| SIL DirectionPlan authoring | Lane 1 | JSON writing, cheap |
| Proxy 480p render (whole film) | Lane 1 | Overnight on 3070 |
| Brother approval | Lane 1 | Brother's couch |
| Hero texture upgrade (SDXL-XL + CN-XL 1024²) | Lane 2 | Needs 12 GB |
| Tier-3 cinematic asset (full-precision Hunyuan-Shape) | Lane 2 | Quality bump |
| **Final 4K render of approved film** | **Lane 3** | 43,200 frames in parallel |
| ffmpeg mux | Lane 1 | CPU |

---

## Cost ceilings (Charter Rule + Law 18 alignment)

| Lane | Monthly cap | Per-job cap | Idle stop |
|------|-------------|-------------|-----------|
| Lane 1 | ₹5K (validation) / ₹12K (POC3) | n/a (already cheap) | n/a |
| Lane 2 | **₹20K hard ceiling** | ₹500 per session | 10-min GPU idle → auto-shutdown |
| Lane 3 | **₹40K hard ceiling per film** | ₹40K | farm shuts at frame 43,200 |

**Defense in depth for Lane 2 + Lane 3 (4-layer guard, see `04_CLOUD_GPU_GUARDRAILS.md`):**
1. Vendor idle-stop (RunPod "stop after X min @ <5% GPU").
2. On-pod systemd watchdog polling `nvidia-smi`.
3. Local-PC hourly cron killing pods older than max-runtime.
4. Vendor spend alert email (warning only).

---

## Why each lane exists — one-liner each

- **Lane 1** because brother already owns the 3070 and nothing in steps 1–4+6 needs more.
- **Lane 2** because brother wants *beauty* — hero textures, hero stills, cinematic showcase frames. Optional. ₹15K/month if he wants it.
- **Lane 3** because 43,200 frames of 4K can't be rendered on one 3070 in any reasonable time. Activated only at film-ship moment, paid once per film, then shut down.

---

## Locked. Do not edit.
