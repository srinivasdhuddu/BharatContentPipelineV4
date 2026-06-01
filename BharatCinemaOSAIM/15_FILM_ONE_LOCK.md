# 15 — Film #1: The Lock

← Back to [AIM.md](./AIM.md)

## 1. Identity

| Field | Value |
|---|---|
| **Title** | *The Man Who Walked Through a Civilization* |
| **FilmId** | `f1-tnarc-2026` |
| **Nativity lane** | Tamil (with Telugu / Hindi / English-IN cross-renders planned post-Phase M) |
| **Protagonist** | Ethan Caldwell — an outsider who walks across the historical arc of Tamil Nadu |
| **Story category** | T6 Historical documentary × T4 Long-form storytelling (9-dial: Genre=Historical, Audience=Family, Duration=Episode/Film) |
| **Target format** | F2 — 2.5D parallax foundational + F18 mythopoetic for select sequences |
| **Target tier** | T720 cloud render at ~₹7,500 per 30-min film |
| **Target run-time** | ~30 minutes (Phase M proxy); 20+ min real duration is PCDU claim #12 |

## 2. The six sequence anchors

Film #1 is locked at six sequence anchors. Phase M renders proxies of each before the visual gate.

| Seq | Anchor | Sub-arc |
|---|---|---|
| **S1** | Origin & Arrival | Ethan Caldwell arrives at the southern coast. First contact with the soil. |
| **S2** | The Walking Begins | Crossing villages, temples, ruins. Time begins to dilate. |
| **S3** | The Civilization Speaks | Encounters with embodied historical figures across eras (Sangam → Chola → Vijayanagara → Modern). |
| **S4** | The Awakening | Ethan recognises he is walking through a single continuous civilization, not separate centuries. |
| **S5** | The Reckoning | Confrontation with what was lost and what was carried forward. |
| **S6** | The Walk That Remains | Ethan exits the frame; the civilization remains. |

Each sequence is its own `PerformancePlan` bundle, signed, with its own ENS curve. The full film is a parent bundle binding S1–S6 by Blake2b.

## 3. The five bound innovations (I1 – I5)

Film #1 binds five Cinema OS innovations into one watchable artefact. Each has a falsifying gate.

| # | Innovation | What it proves |
|---|---|---|
| **I1** | Real scene composition (assets + lighting + cinematic camera at 1920 × 1080) | Phase A → Phase M closes: bare armature → composed cinematic frame |
| **I2** | Rigged animation with phoneme-driven lipsync | Performance Runtime is not a placeholder |
| **I3** | Adaptive BGM aligned to ENS-derived beats | Acoustic Runtime engages |
| **I4** | World reactivity (wind / fog / light tilt) across S1–S6 | Environment Runtime engages |
| **I5** | Cross-sequence identity preservation (Ethan's `IdentityHash` byte-identical across S1–S6) | PCDU is real, not aspirational |

## 4. Why this film, this protagonist

- **A Tamil Nadu Arc** anchors Cinema OS to its Indic root without requiring religious-mythology defaults.
- **An outsider protagonist** (Ethan Caldwell) lets the film be readable to non-Tamil audiences while keeping the civilization first-class.
- **Walking** as the core verb keeps `walk` (Performance Runtime, [13_INTERACTIVE_WORLDS_AND_CHARACTERS.md](./13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §3) load-bearing — the most reusable acting verb in the vocabulary.
- **Civilization-as-character** forces world persistence (CMR / E39) to engage. The world has to remember.
- **F2 + F18** mix forces both foundational and mythopoetic format paths through the same pipeline.

## 5. Phase M ↔ Film #1 mapping

| Phase M sub-phase | Film #1 deliverable |
|---|---|
| M1 | repo hygiene (`outputs/` ignored) |
| M2 | Asset surface: Ethan + 4 era-figures + 6 era environments + signed `AssetBundle` |
| M3 | I1 — real scene composition for S1 |
| M4 | I2a — rigged animation for S2 |
| M5 | I2b — phoneme lipsync for S3 |
| M6 | I3 — adaptive BGM bound to S1–S6 |
| M7a | Blender smoke run for S1 — pause for brother's eyes |
| M7b | Visual gate pass → commit |
| M8 | I4 — world reactivity across all sequences |
| M9 | I5 — cross-sequence identity preservation; UAT |
| M10–M12 | Deployment prep + final seal |

After M9 UAT acceptance, Roadmap C (PCDU + E1–E7 AIM ledger) takes Film #1 from "real cinematic output proxy" to **"12-claim provable artefact"**.

## 6. The watchable handshake

Final render of Film #1 is authorised only by the trigger phrase:

```
proceed brother render f1-tnarc-2026
```

This phrase is reserved for the moment all Phase M sub-phases have passed visual gates and PCDU claim coverage is ≥ 10 / 12.

## 7. After Film #1

The next films are not yet locked. The discipline is: **Film #1 must ship first** before the second film is named. No parallel film tracks. No "let's do two at once". One world at a time, fully proved, then the next.

## 8. The cultural commitment in this film

Film #1 is intentionally **not a Bhagavad Gita rendering** (despite Krishna–Arjuna being the natural T7 anchor). The first film is a Tamil Nadu Arc because:

- It forces history-axis storytelling (not myth-axis).
- It forces multi-era continuity (not single-era set-piece).
- It forces civilization-as-character (not god-as-character).
- It establishes that Cinema OS can do Indic culture **without** defaulting to pan-Indian mythology.

This frames the system honestly: Indic-rooted, regionally-particular, civilization-aware — and ready to extend to the rest of India and the world after S6 ships.

---

## 9. Render-tier binding (Lane 3 default — T720 + Topaz upscale)

> **Amended 2026-05-22** after the file-by-file audit of `src/CompletedAlready/_moved/src/MyBrothersRealHelp/BrothersQualityAndBudgetInnovation/03a_RESOLUTION_LADDER_FOUR_TIERS.md`. Film #1 binds to the **default render tier T720**, with **no per-film T1080 / T2K / T4K permission** issued. See also [`16_QUALITY_BUDGET_INNOVATION.md` §10](./16_QUALITY_BUDGET_INNOVATION.md).

| Attribute | Value |
|---|---|
| **Render tier (Lane 3)** | **T720** — 1280 × 720, 24 fps, 5-6 Mbps H.264 |
| **Lane 3 cost ceiling** | **₹7,500** (cloud render) |
| **Distribution master** | 1080p — produced **locally** by Topaz Video AI / Real-ESRGAN upscale of the T720 cloud render |
| **YouTube ladder** | 720p + 1080p both auto-encoded by YouTube from the local 1080p master |
| **`RenderTierPermission` for `f1-tnarc-2026`** | **NOT ISSUED** — none requested; none required |
| **Cycles hero passes** | only on a small number of climax shots inside S4 / S5 (PCDU claim #6 budget) |
| **Audio** | AAC stereo, 48 kHz, 192 kbps |

Reason-trace at render time: `cinema.dial.render.tier|default-t720` then `cinema.dial.render.upscale|local-topaz:t720->1080p`. If at any point a higher tier becomes appropriate (festival / theatrical), the brother-locked unlock phrases are:

| Tier | Trigger phrase |
|---|---|
| T1080 | `proceed brother unlock 1080p for f1-tnarc-2026` |
| T2K   | `proceed brother unlock 2k for f1-tnarc-2026` |
| T4K   | `proceed brother unlock 4k for f1-tnarc-2026` |

No upgrade is anticipated for the watchable proxy ship.
