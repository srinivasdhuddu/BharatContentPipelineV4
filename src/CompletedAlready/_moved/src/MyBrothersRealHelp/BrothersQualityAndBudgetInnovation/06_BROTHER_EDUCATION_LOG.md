# 06 — Brother Education Log (Frozen Answers)

> **Status:** LIVE — append-only. Each entry freezes an answer brother
> has accepted, so we never re-explain it.

---

## E1 — "Why does render cost 10× the assets?" (2026-05-21)

**Brother's question:** "if scene is created with directions and all 9 intelligence, why is there a separate expensive render?"

**Answer accepted:** Assets are 3D **blueprints** (mesh, rig, textures) — built once, cheap, reusable. The render is **light simulation**: for a 30-min film at 4K@24fps, the renderer must compute light bouncing through 43,200 frames × 8.3M pixels each. That physics simulation is the expensive part. Same camera positions appear in both moments — **authored** in step 2 (1 JSON line, cheap) and **executed** in step 5 (43,200 light simulations, expensive).

**Locked in:** `01_PIPELINE_FIVE_STEPS.md`.

---

## E2 — "What is local vs cloud GPU for, exactly?" (2026-05-21)

**Brother's question:** "not clear what is cloud gpu and in our local needs clarification"

**Answer accepted:** Three lanes.
- **Lane 1 (local 3070):** asset build, plan authoring, proxy render, approval, mux. ~₹3–5K/month.
- **Lane 2 (cloud A100 burst):** optional beauty upgrades — hero textures, occasional Tier-3 assets. ₹15K/month ceiling. Brother decides.
- **Lane 3 (cloud render farm):** ONLY pipeline step 5 — final 4K render of an approved DirectionPlan. ~₹34K per 30-min film, paid once per film, farm shuts down after.

**Locked in:** `02_LANES_LOCAL_VS_CLOUD.md`.

---

## E3 — "30-min and 2-hr cinema — possible? cost?" (2026-05-21)

**Brother's question:** "if scene demands mins of visuals how it can render whole 30-min, max 2-hr cinema?"

**Answer accepted:**
- 30-min hero @ 4K = ~43,200 frames → ~₹37,500 all-in.
- 2-hr cinema @ 4K = ~172,800 frames → ~₹1.4 lakh all-in.
- A single A100 would take ~3 weeks for 30-min film → infeasible. **Parallel spot farm (~10 A100 GPUs)** finishes in ~3 days.
- Library compounding: by film #100 the cost floor is just the render farm bill (~₹34K) because assets are amortized to ~zero.

**Locked in:** `03_COST_MODEL_PER_FILM.md`.

---

## E4 — "Will I burn ₹50K forgetting an instance overnight?" (2026-05-21)

**Brother's question:** implied, after seeing $1.89/hr × 24hr × forgotten weekend = catastrophic.

**Answer accepted:** 4-layer defense:
1. Vendor idle-stop (10 min @ <5% GPU)
2. On-pod systemd watchdog (independent of vendor)
3. Local-PC hourly cron kills pods >12hr old
4. Spend alert email (warning only)

Plus per-job ₹ cap declared up front. Plus mandatory 3-min ₹15 smoke test before any real session.

**Locked in:** `04_CLOUD_GPU_GUARDRAILS.md`.

---

## E5 — "OWN3D scope vs SIL scope" (2026-05-21)

**Brother's question:** child confusion — does child create scenes or only assets?

**Answer accepted:** Child = **substrate only** (mesh, rig, textures, blendshapes, env Geometry Nodes, signed manifest). Child NEVER does scenes, camera, lighting, or render. Parent's SIL = soul (camera, performance, emotion, BGM, cuts). Parent's render farm = the actual cinema render. Verbatim from file 16: *"OWN3D gives us the body. SIL gives us the soul."*

**Locked in:** `../../CompletedAlready/SIL_Research/16_OWN3D_CHILD_HANDSHAKE.md` (archival 2026-05-22) + child directive 003.

---

## How to use this file

When brother asks a question that was already answered + accepted here, parent points to the entry instead of re-explaining. If brother's understanding has changed (rare), parent files a **revision entry** (E1-rev, E2-rev …) instead of editing the original.
