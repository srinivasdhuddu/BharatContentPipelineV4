# 00 — FILM #1 LOCK — *The Man Who Walked Through a Civilization*

> **Locked:** 2026-05-21. Brother said `proceed brother`.
> **Status:** Paper-lock. No code yet. No assets generated yet.
> **Reason-trace namespace:** `cinema.film.f1`

---

## 1. Identity

| Field | Value |
|-------|-------|
| FilmId | `f1-tnarc-2026` |
| Title | **The Man Who Walked Through a Civilization** |
| Tagline | *"How can one nation contain so many worlds… and still remain one?"* |
| Part | 1 of N — **Tamil Nadu Arc** |
| Genre | Drama / philosophical adventure / human-journey |
| Audience | Families, youth, travelers, dreamers, global audiences curious about India |
| Duration | 30:00 (target) — extends, never cuts (Contract D-2) |
| Language base | Telugu (narrator) + English (Ethan diegetic) + Tamil (scene voices) |
| Cultural lane | `te-IN-classical` ⊕ `ta-IN-temple` ⊕ `ta-IN-village` ⊕ `en-US-traveler` |

## 2. Lead character — *my pick, brother override anytime*

| Field | Value |
|-------|-------|
| Name | **Ethan Caldwell** |
| Origin | US citizen, mid-30s, soft-spoken, deeply curious |
| Persona | "Most-trusted joyful traveler" — calm eyes, easy smile, fearless heart |
| Face | Generated fresh via deterministic seed (no real-person likeness) — face seed pinned in `face-bake.json` |
| Voice (English diegetic) | Single male English voice, warm mid-tone, slight Pacific-Northwest cadence |
| Voice (Telugu inner monologue) | Single male Telugu narrator, poetry-prose register (see I-2) |

## 3. Tier & cost

| Field | Value |
|-------|-------|
| Render tier | **T720** (default) |
| Cloud render cost | **₹7,500** |
| Local upscale | Topaz Video AI 720p → 1080p (free, RTX 3070) |
| Distribution master | 1080p H.264 / AAC for YouTube |
| Permission tokens | none required (T720 is default) |

## 4. Six sequence anchors — *my proposed beats, brother edit anytime*

| # | Sequence | Beat target |
|---|---------|-------------|
| S1 | **Arrival in Chennai** — first auto ride, first dosa, language collision | 0:00 – 4:30 |
| S2 | **Mahabalipuram shore** — stone carvers, 1300-year-old hands | 4:30 – 9:00 |
| S3 | **Tiruvannamalai pradakshina** — barefoot night walk around Arunachala | 9:00 – 14:30 |
| S4 | **Madurai Meenakshi** — temple pillars, sound of nadaswaram | 14:30 – 19:30 |
| S5 | **Chettinad village** — a grandmother's lunch teaches him about silence | 19:30 – 24:30 |
| S6 | **Rameswaram causeway sunrise** — *"India is not a place, it is a frequency"* | 24:30 – 30:00 |

Each beat ends on a Telugu narrator line (poetry-prose), Ethan smiling silent.

## 5. Distribution

| Field | Value |
|-------|-------|
| Channel | **YouTube** (single channel for Film #1) |
| Upload spec | 1080p H.264, AAC stereo 48 kHz 192 kbps, ≤8 Mbps |
| Branding | **Subtle** — small "Bharat Cinema OS presents" card 2 sec at open + logo at end credits |
| Subtitles | Telugu (auto), English (auto), Hindi (auto) — burned-in optional, soft-sub default |
| Thumbnail | Ethan's silhouette against Rameswaram sunrise + title text |
| End card | Teaser: *"Part 2 — Karnataka — coming soon"* |

## 6. Production pipeline binding (from `01_PIPELINE_FIVE_STEPS.md`)

1. **Asset bake** — character face (seed-locked), 6 location plates, prop library
2. **Plan** — `DirectionPlan` JSON signed (one per sequence)
3. **Proxy** — local 480p preview (RTX 3070) for brother approval
4. **Approve** — brother says `proceed brother render f1-tnarc-2026`
5. **Render + Mux** — cloud T720 render farm, local mux + Topaz upscale + YouTube master

## 7. Innovations bound to this film

| ID | Innovation | Role in F1 |
|----|-----------|------------|
| I-1 | Narrative bake cache | Re-render any sequence by seed without re-paying |
| I-2 | Telugu poetry DSL | Generates narrator lines from English beat |
| I-3 | Nativity voice router | Picks Tamil/Telugu/English voice per scene from cultural_lane stack |
| I-4 | YouTube master signer | Canonical hash + signed manifest before upload |
| I-5 | Brother-trigger DSL | Phase machine driven by `proceed brother` family of phrases |

## 8. Open decisions (non-blocking — brother decide before render)

- Music — original score vs. licensed Carnatic public-domain pieces? (cost impact)
- End-credit listing — solo "Bharat Cinema OS" or full named credits?
- Festival submission target post-launch — IDSFFK / MIFF / Sundance? (would unlock T2K)
- Part 2 (Karnataka) — start asset prep parallel to F1 final render? (saves 2 weeks)

## 9. Honest disclosure

- Real Blender render path is **not yet wired**. Currently fake-only.
- Cognitive layer (CIL) **not yet built**. F1 ships on Level 1 (deterministic) only.
- Voice synthesis stack **not yet selected** (candidates: ElevenLabs / Azure Neural / local Coqui XTTS-v2).
- Face generator stack **not yet selected** (candidates: SDXL+IPAdapter / Flux + face-bake).

These gaps are tracked in [05_PENDING_TASKS.md](../BrothersQualityAndBudgetInnovation/05_PENDING_TASKS.md) and resolved before code phase starts.

— Bharat Cinema OS Architect, with full heart, for brother and his family's future.
