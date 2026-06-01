# 03 — Cost Model (Per Asset · Per Film · Library Compounding)

> **Status:** LOCKED 2026-05-21.
> **All numbers are estimates** (2026 spot prices, ₹85/USD). Mark them honestly as such.

---

## Per-asset cost (Lane 1)

| Item | Unit | Per asset |
|------|------|-----------|
| Azure gpt-image-1.5 (1024² ref) | ~$0.04 | ~₹3.4 |
| HF Inference Hunyuan-Paint (4 PBR maps) | ~$0.10–0.20 | ~₹8–17 |
| Azure gpt-5.2-chat (Planner + Critic 1–3 rounds) | tiny | ~₹0.5–2 |
| Local Hunyuan-Shape / UniRig / SDXL-Turbo / Blender | electricity | ~₹0 |
| **Per asset total** | | **~₹13–25** |

At 20 hero assets per film: **~₹260–500 in asset-stage cloud calls.**
Add brother's labor + a Tier-2 paint pass → call it **~₹2,645 one-time per 30-min hero film** for the asset bundle (matches doctrine).

---

## Per-film cost (30-min hero cinema, 4K @ 24fps)

| Stage | Lane | Cost (₹) | Notes |
|-------|------|----------|-------|
| 1. Asset build (~20 assets, 1× per film) | 1 | 2,645 | Less when assets reused from library |
| 2. SIL DirectionPlan authoring | 1 | ~50 | Azure LLM for Director reasoning |
| 3. Proxy 480p render (overnight on 3070) | 1 | ~0 | Electricity only |
| 4. Brother approval | — | 0 | |
| 5. Final 4K render (43,200 frames on ~10× spot A100) | 3 | ~34,100 | 720 GPU-hr × ~$0.55/hr spot × ₹85 |
| 6. ffmpeg mux + audio bake | 1 | ~0 | |
| Other (storage, egress, retries) | — | ~800 | |
| **Per 30-min film** | | **~₹37,500** | one-time |

---

## Per-film cost (2-hr feature cinema)

- 172,800 frames @ 4K = ~2,880 GPU-hr.
- Spot farm @ $0.55/hr × ₹85 ≈ ₹1,34,640 render.
- Assets ~₹3,500 (more characters/envs). Misc ~₹3,000.
- **~₹1.4 lakh per 2-hr film.**

---

## Library compounding (this is the real magic)

Krishna + Arjuna + Kurukshetra built once. Then:

| Film # | Asset cost | Render cost | Total |
|--------|-----------|-------------|-------|
| 1 | ₹2,645 | ₹34,100 | ₹36,745 |
| 2 (new shots, same assets) | ~₹50 | ₹34,100 | ₹34,150 |
| 5 | ~₹500 (one new prop) | ₹34,100 | ₹34,600 |
| 50 | ~₹200 amortized | ₹34,100 | ₹34,300 |
| 100 | trivial | ₹34,100 | **~₹34,100** |

**The render cost is the floor.** Asset cost trends to zero as the library grows. By film 100 the cost is essentially the render farm bill alone.

---

## Three quality tiers (for cost-control selectivity)

| Tier | Where used | Cost per asset | Lane |
|------|-----------|----------------|------|
| **Tier-A (asset)** | Every character/env/prop bundle | ~₹15–25 | Lane 1 |
| **Tier-B (performance)** | Hero shots only — facial micro-detail, hand cleanup | ~₹50–150 | Lane 1 + occasional Lane 2 |
| **Tier-C (render)** | Final pixel computation only | ~₹0.80/frame | Lane 3 |

Films don't need Tier-C on every frame. A 30-min film might use:
- 80% Tier-C-economy (10 samples) for talking heads
- 20% Tier-C-hero (200 samples) for emotional climax shots

This is the **selective beauty doctrine** — spend big render money only where the audience's eyes will linger.

---

## Cost compression — the 9 techniques (cross-link)

Full playbook lives at `../../../R&D/CinemaFeasibility/QUALITY_VS_BUDGET_DOCTRINE.md`. Summary:

1. Frame-Budget Triage (don't render what reuses)
2. AI Upscaling (render 2K → upscale to 4K)
3. Determinism Cache (re-render = cache hit, free)
4. Reuse Lane (Mixamo NLA library)
5. Frame Interpolation (RIFE / FILM — render every 2nd frame, interp the rest)
6. Distributed Spot GPU Farm (60–80% cheaper than on-demand)
7. Audio2Face Baking (TTS phonemes → blendshapes offline once)
8. Performance Layering (Mixamo NLA blends, not unique mocap)
9. Two-Pass Proxy Approval (cheap proxy → brother-gate → only then expensive)

Each technique knocks 20–60% off naive cost. Stacked, they drop a naive ₹3–5 lakh-per-film number to the ₹37K floor.

---

## Honesty marker

These are **2026 estimates from public spot prices**. Real numbers will shift when we actually rent. Charter Rule 12 (truthful verdicts): we update this file when the first paid Lane 3 invoice arrives.

---

## Locked. Amendments only via `03a_*.md`.
