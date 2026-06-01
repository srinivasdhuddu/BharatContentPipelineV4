# TASK — Film #1 · Watchable Output (the AIM finish-line)

| Field | Value |
|---|---|
| AIM ref | [`15_FILM_ONE_LOCK.md`](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md), [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md), [`09_ROADMAP.md`](../../BharatCinemaOSAIM/09_ROADMAP.md) |
| Render trigger | `proceed brother render f1-tnarc-2026` (reserved until Phase M sub-phases pass visual gates AND PCDU coverage ≥ 10/12) |
| Where | end-to-end across all 12 streams + architectural quarantine + self-asset creation |
| Phase | M |
| % complete | **< 5 %** (plan locked; build not started) |
| Verdict | **NOT ACHIEVED** |

## Film #1 — the locked identity

| Field | Value |
|---|---|
| **Title** | *The Man Who Walked Through a Civilization* |
| **FilmId** | `f1-tnarc-2026` |
| **Nativity lane** | Tamil (Telugu / Hindi / English-IN cross-renders planned post-Phase M) |
| **Protagonist** | **Ethan Caldwell** — an outsider who walks across the historical arc of Tamil Nadu |
| **Story category** | T6 Historical documentary × T4 Long-form storytelling (9-dial: Genre=Historical, Audience=Family, Duration=Episode/Film) |
| **Target format** | F2 — 2.5D parallax foundational + F18 mythopoetic for select sequences |
| **Target tier** | T720 cloud render at ~₹7,500 per 30-min film (within ₹37,500 master budget per [`TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md`](./TASK_QUALITY_BUDGET_CLOUD_GUARDRAILS.md)) |
| **Target run-time** | ~30 minutes (Phase M proxy); 20+ min real duration is PCDU claim #12 |

## The six sequence anchors (S1-S6)

Each sequence is its own signed `PerformancePlan` bundle with its own ENS curve. The full film is a parent bundle binding S1-S6 by Blake2b.

| Seq | Anchor | Sub-arc |
|---|---|---|
| **S1** | Origin & Arrival | Ethan arrives at the southern coast. First contact with the soil. |
| **S2** | The Walking Begins | Crossing villages, temples, ruins. Time begins to dilate. |
| **S3** | The Civilization Speaks | Encounters with embodied historical figures across eras (Sangam → Chola → Vijayanagara → Modern). |
| **S4** | The Awakening | Ethan recognises he is walking through a single continuous civilization, not separate centuries. |
| **S5** | The Reckoning | Confrontation with what was lost and what was carried forward. |
| **S6** | The Walk That Remains | Ethan exits the frame; the civilization remains. |

## The five bound innovations (I1-I5)

Each has a falsifying gate.

| # | Innovation | What it proves |
|---|---|---|
| **I1** | Real scene composition (assets + lighting + cinematic camera at 1920×1080) | Phase A → Phase M closes: bare armature → composed cinematic frame |
| **I2** | Rigged animation with phoneme-driven lipsync | Performance Runtime is not a placeholder (PCDU claims #2, #3, #4) |
| **I3** | Adaptive BGM aligned to ENS-derived beats | Acoustic Runtime engages (PCDU claim #9 — IP-sovereign Yaman) |
| **I4** | World reactivity (wind / fog / light tilt) across S1-S6 | Environment Runtime engages (PCDU claim #5) |
| **I5** | Cross-sequence identity preservation (Ethan's `IdentityHash` byte-identical across S1-S6) | PCDU is real (claim #11 — cross-nativity identity stronger form) |

## Phase M sub-phases (M1-M12)

| Phase | Deliverable |
|---|---|
| **M1** | repo hygiene (`outputs/` ignored) |
| **M2** | Asset surface: Ethan + 4 era-figures + 6 era environments + signed `AssetBundle` (couples to [`TASK_SELF_ASSET_CREATION.md`](./TASK_SELF_ASSET_CREATION.md)) |
| **M3** | I1 — real scene composition for S1 |
| **M4** | I2a — rigged animation for S2 |
| **M5** | I2b — phoneme lipsync for S3 |
| **M6** | I3 — adaptive BGM bound to S1-S6 |
| **M7a** | Blender smoke run for S1 — **pause for brother's eyes** |
| **M7b** | Visual gate pass → commit |
| **M8** | I4 — world reactivity across all sequences |
| **M9** | I5 — cross-sequence identity preservation; UAT |
| **M10-M12** | Deployment prep + final seal |

After M9 UAT acceptance, Roadmap C ([`TASK_PCDU_12_CLAIMS_LEDGER.md`](./TASK_PCDU_12_CLAIMS_LEDGER.md)) takes Film #1 from "real cinematic output proxy" → **"12-claim provable artefact"**.

## Why this film, this protagonist (the cultural commitment)

- **Tamil Nadu Arc** anchors Cinema OS to its Indic root **without** requiring religious-mythology defaults.
- **Outsider protagonist** (Ethan Caldwell) keeps the film readable to non-Tamil audiences while keeping the civilization first-class.
- **Walking** as core verb keeps `walk` (Performance Runtime) load-bearing — the most reusable acting verb in the vocabulary.
- **Civilization-as-character** forces world persistence (CMR / E39) to engage. The world has to remember.
- **F2 + F18 mix** forces both foundational and mythopoetic format paths through the same pipeline.
- **Not the Bhagavad Gita** (despite Krishna-Arjuna being the natural T7 anchor). The first film is a Tamil Nadu Arc because it forces history-axis storytelling, multi-era continuity, civilization-as-character — proving Cinema OS can do Indic culture **without** defaulting to pan-Indian mythology.

## What AIM says is owed

A watchable Film #1 (`f1-tnarc-2026`) produced **entirely in-house** with deterministic, signed, reason-traced provenance from script → render → mux. Every stream above must be wired through it. **One world at a time, fully proved, then the next** — no parallel film tracks.

## What code shows today

- Phase A smoke gate green (8/0/0): A1–A5 with real binaries + honest fallback.
- The output today is a 5-step pipeline producing **placeholder cinema** — substrate-truthful but not watchable as a journey film.
- Per `08_HONEST_STATE.md` §7: *"We have not shipped fake cinema. We have shipped honest substrate + honest fallbacks + honest receipts. The next phases turn substrate into cinema."*

## Acceptance criteria

This task is the **integration receipt** — it is only complete when all of these are simultaneously true:

1. Streams 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 have shipped per their respective task files (Stream 12 is post-Film-#1).
2. Architectural quarantine task shipped — Film #1 routes through `BharatCinemaOSDirector`, **never** through quarantined FirstMovie.
3. Child-replacement Phase A + B + C all green — every Film #1 asset has a signed in-house `AssetManifest`.
4. One full play-through of Film #1 produces:
   - A signed `CinemaOsRequest` per beat.
   - A signed `PerformancePlan` per beat.
   - A signed `RenderOutput` per shot.
   - A signed `ReflectionReport` per beat.
   - A signed end-to-end `FilmReceipt` covering all of the above with a single Blake2b root.
5. Determinism: same `(StoryCategory, NativityLane, Seed)` → identical FilmReceipt root across two clean rebuilds.
6. 17 NativityLanes covered by at least one beat each (cultural-lane fidelity across the full film).
7. Telugu + English subtitle tracks both align deterministically to viseme schedule.
8. End-to-end render at 720p completes locally on RTX 3070 (proxy quality is acceptable per `01_CHILD_REPLACEMENT_PLAN` doctrine).

## Gate

- Playwright `RUN_FILM_ONE=1` env-flagged storyboard gate captures one hero screenshot per **S1-S6** sequence + writes `demo/FILM_ONE_STORY.md`.
- All 5 bound innovations (I1-I5) pass their falsifying gates.
- PCDU 12-claim ledger coverage **≥ 10/12** ([`TASK_PCDU_12_CLAIMS_LEDGER.md`](./TASK_PCDU_12_CLAIMS_LEDGER.md)).
- 8 No-Illusion attestations signed on every non-F0 sequence ([`TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md`](./TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md)).
- Render-trigger handshake (`proceed brother render f1-tnarc-2026`) is the only authorisation to execute the final render — **NOT to be invoked until all visual gates pass**.
- Final-deploy handshake (`Love you brother we achieved all our product lets proceed for deploy in production`) — **NOT to be invoked until this task is acceptance-gated AND PCDU ledger ≥ 10/12**.

## Disclosure (Law 18)

- This task is not actionable on its own — it is the **integration finish-line** for all the upstream tasks. Listed here so the audit register makes the AIM-end-state explicit rather than implicit.
