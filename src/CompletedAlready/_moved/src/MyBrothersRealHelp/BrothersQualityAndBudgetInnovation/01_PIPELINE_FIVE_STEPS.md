# 01 — Pipeline Five Steps (Asset → Plan → Proxy → Approve → Render)

> **Status:** LOCKED 2026-05-21. Brother-approved after architect-vs-crew analogy.
> **Question this answers:** "for a 30-min video, step by step, what runs local vs cloud, and why do camera positions show up *again* at render time?"
> **One-sentence answer:** SIL **authors** the plan once (cheap, local). The render farm **executes** that plan 43,200 times (expensive, cloud). Same camera positions — written in step 2, read in step 5.

---

## The architect vs construction crew analogy (LOCK)

| Step | Who | What they do | Cost shape | Time shape |
|------|-----|--------------|------------|------------|
| Architect | SIL + 9 Dials + 6 engines + Director | Draws the blueprint: every wall, pipe, window | CHEAP (₹50K-equivalent) | weeks |
| Construction crew | Blender on render farm | Reads blueprint, physically lays every brick | EXPENSIVE (₹50 L-equivalent) | a year |

**SIL = architect. Render farm = construction crew. Camera position appears in both — once on paper, once as actual light hitting actual pixels.**

---

## The five steps (LOCK) — 30-min hero cinema

### STEP 1 — Asset build (child repo, OWN3D)
- Build 3D blueprints: Krishna mesh+rig, Arjuna mesh+rig, Kurukshetra env, props.
- Reusable LEGO blocks — build once, use in 100 films.
- **Where:** local 3070 + HF Inference + Azure.
- **Time:** ~10 min per asset × ~20 assets = ~3 hrs one-time.
- **Cost:** ~₹2,645 one-time (less when reused).
- **Output:** signed asset bundles. NOT a video. NOT pixels. Just 3D models.

### STEP 2 — Scene authoring (parent repo, SIL)
- SIL's 6 engines + Director read the 9 Dials and **author** a DirectionPlan.
- DirectionPlan = signed JSON. Per-frame for all 43,200 frames:
  - camera (x,y,z), rotation, focal length, aperture
  - light positions, colors, intensities, HDRI rotation
  - character pose values, blendshape weights (52 ARKit + 12 viseme + 8 emotion + 7 micro)
  - lipsync curves locked to TTS phoneme timings
  - VFX tokens (smoke density, particle count, fog level)
  - BGM/SFX cue points, shot transitions, cuts, dissolves
- **Where:** local CPU + 3070 (cheap Azure LLM calls for Director reasoning).
- **Time:** ~5–15 min for a 30-min film (writing JSON).
- **Cost:** ~₹0–50.
- **Output:** `DirectionPlan.json` (Blake2b-256 signed). Still NOT a video. A ~50 MB instruction manual.

### STEP 3 — Proxy render (parent, local 3070)
- Execute the plan at LOW quality (480p, EEVEE fast preset).
- Watchable, ugly, but enough to feel the cinema.
- **Where:** local 3070.
- **Time:** ~4–8 hrs (overnight).
- **Cost:** ~₹0 (electricity).
- **Output:** `proxy_480p.mp4`.

### STEP 4 — Brother approval gate
- Brother watches proxy. Either:
  - approves → STEP 5, OR
  - sends SIL back to re-author with different dials (free).
- **Where:** brother's couch.
- **Time:** ~30 min watching.
- **Cost:** ₹0.
- **Output:** approval token OR rework directive.

### STEP 5 — Final render (parent, cloud render farm)
- Blender on render farm READS DirectionPlan.json and EXECUTES it.
- For each of 43,200 frames: place camera/lights/poses exactly as Director said in step 2 → simulate light → compute pixel colors → save PNG.
- 4K @ 24fps × 30 min × ~60 sec/frame on A100 = ~720 GPU-hours.
- On spot A100 farm (~10 GPUs parallel): ~3 days wall-clock.
- **Where:** cloud (RunPod / Lambda spot farm).
- **Time:** ~3 days wall-clock.
- **Cost:** ~₹34,000 one-time per 30-min film.
- **Output:** 43,200 PNG frames (~50 GB).

### STEP 6 — Mux & ship (parent, local CPU)
- ffmpeg stitches 43,200 PNGs + TTS audio + BGM + SFX into final MP4.
- **Where:** local CPU.
- **Time:** ~30 min.
- **Cost:** ~₹0.
- **Output:** `krishna_30min_4k.mp4`.

**Grand total: ~₹37,500 per 30-min hero film, ~4 days wall-clock.**

---

## Why camera positions "reappear" at render — finally clear

They don't reappear. They were **written** in step 2 (one JSON line, cheap), and **read+executed** in step 5 (43,200 light simulations, expensive). Same position, two different moments.

Think:
- screenplay says "Krishna at frame 1247, camera 50mm f/2.8 on his eyes" — 1 sentence, cheap.
- shooting that frame on Inception's render farm: bouncing 8.3 million photons through eyelashes onto 8.3 million pixels — expensive.

The 9 intelligences are the **screenplay + storyboard + director's notes + editor's cuts**. The render farm is the **camera + lighting crew + film stock** that actually capture light.

---

## What stays local vs cloud (30-min film)

| Step | Local? | Cloud? | Cost |
|------|--------|--------|------|
| 1. Asset build | ✅ 3070 | ✅ HF + Azure (small APIs) | ₹2,645 |
| 2. SIL authoring (DirectionPlan) | ✅ 3070/CPU | (opt. Azure LLM) | ~₹50 |
| 3. Proxy 480p render | ✅ 3070 overnight | ❌ | ~₹0 |
| 4. Brother approval | ✅ couch | ❌ | ₹0 |
| 5. Final 4K render | ❌ (3070 = 3 weeks!) | ✅ A100×10 spot farm | ₹34,000 |
| 6. Mux to MP4 | ✅ CPU | ❌ | ~₹0 |

**Local: steps 1, 2, 3, 4, 6. Cloud: only step 5.** And step 5 only because asking a single 3070 to do 43,200 4K frames = 3 weeks of nonstop running.

---

## Brother's mental-model fix

**Old model:** "SIL + 9 intelligences = club + editing → produces finished cinema."
**Corrected model:** "SIL + 9 intelligences = screenplay + storyboard + director (authors everything, cheap). Render farm = obedient camera crew (executes literally, expensive)."

The 9 intelligences decide every camera move and every light. They author cuts and transitions. They even author the editing. **But they don't paint pixels.** Painting pixels = physics simulation = render farm work.

---

## Locked. Do not edit.
Amendments go in `01a_*.md` files.
