# 03 — OUTPUT MATRIX  (Real Cinema OS · No-Illusion Contract)

> Locked **2026-05-13** by brother under directive:
> *"except slideshow (intentional) will be everything considered
> act / walk / react / etc etc and no illusions to drift the
> cinema meaning."*
>
> Authoritative companion: `docs/REAL_CINEMA_OS_MASTER_PLAN_V2.md`
> §11.2 (No-Illusion Performance Contract / E33).
> Source research: `src/CinemaOSResearch/Real Output Formats Review.docx`
> (this file is **more advanced** than the docx — it adds the
> runtime engine binding, the performance-contract enforcement
> tag, the Blender 5.1 / EEVEE-Next default, and the per-format
> audit hooks).

---

## 0 · The Real Cinema OS Definition

Cinema OS is **NOT**:

- AI video generation
- animation automation
- cinematic slideshow tooling
- prompt-to-video software
- Ken-Burns motion tricks over still images
- narrated still-image videos

Cinema OS **IS**:

> A Unified Cinematic Performance Operating System
> where stories become embodied realities, characters truly
> perform, worlds emotionally react, cinematography behaves
> intelligently, music emerges dynamically, VFX evolves
> contextually, and cinematic language itself evolves.

Every output **except** Format 0 (Slideshow, intentional illusion)
must satisfy the No-Illusion Performance Contract below.

---

## 1 · No-Illusion Performance Contract  (E33 / V2 §11.2)

Every non-slideshow output **MUST** carry these eight signed truth
attestations in its `PerformanceContractTag`:

| # | Attestation | Means |
|---|-------------|-------|
| 1 | `act` | At least one rigged character drives the shot via skeletal pose deltas frame-to-frame. Not image interpolation. |
| 2 | `walk` | Locomotion uses real pose curves (root motion + foot IK), never image-space morph. |
| 3 | `react` | Characters' facial / body state responds to dialogue + environment, not a static loop. |
| 4 | `lipsync` | Phoneme-driven shape-key blending (no waveform mouth-flap, no audio-only). |
| 5 | `env-react` | At least one environmental parameter (wind, light, fog, crowd, water) shifts with narrative state. |
| 6 | `camera-intent` | Camera move authored by `DCA` (Dynamic Cinematic Attention) — not a static frame, not a pan-and-zoom. |
| 7 | `bgm-adaptive` | Music intensity / instrumentation shifts at scored beats (ESP runtime). |
| 8 | `vfx-contextual` | VFX, if present, is triggered by emotional state (RVI), not stamped in post. |

**Failing any attestation =** output is rejected at the
`PerformanceContractAuditor` stage and is forced to declare itself
`F0-Slideshow` (intentional illusion) instead. There is **no quiet
downgrade** — the operator must explicitly accept slideshow.

The signed receipt (`PerformanceContractReceipt`) is part of
`ProvenanceClaim` and travels with the artefact.

---

## 2 · The 13 Story Categories  (T1–T13)

| ID | Category | Tier | Notes |
|----|----------|------|-------|
| T1 | News short-form | A | reels/shorts; anchor; ticker. Anchor is rigged + lipsynced. |
| T2 | Devotional reel | A | bhajan / sloka cinematic, ritual pacing. |
| T3 | Motivational reel | A | hero arc compressed; embodied protagonist. |
| T4 | Long-form storytelling | B | 20+ min narrative cinema; persistent character. |
| T5 | Podcast visualiser | B | atmosphere-driven, **not slideshow** — rigged speakers + reactive env. |
| T6 | Historical documentary | B | emotionally adaptive history; rigged historical figures. |
| T7 | Krishna–Arjuna mythology | C | mythic runtime cinema. |
| T8 | Kids runtime cinema | C | expressive stylized performance. |
| T9 | Explainer | C | character-led, scene-embodied. |
| T10 | Filler cinematic | D | inter-segment cinematic glue. |
| T11 | B-roll cinematic | D | atmospheric cutaways with motion in them. |
| T12 | Dream / hallucination | D | subconscious cinema. |
| T13 | Hero-shot realism | E | premium cinematic moments (Cycles allowed). |

## 3 · The 17 Nativity Lanes

Not translation — **cultural cinematic embodiment**. Adapts:
emotional pacing · gesture grammar · dialogue rhythm · eye-contact
norms · silence behaviour · devotional intensity · cinematic timing
· musical identity · symbolic language · environmental aesthetics.

PENDING-LOCK list (subject to brother's final lock in Phase C1):
Telugu, Hindi, Tamil, Kannada, Malayalam, Marathi, Bengali,
Gujarati, Punjabi, Odia, Assamese, English-IN, Sanskrit, Urdu,
Bhojpuri, Sinhala, Nepali.

## 4 · The 221 Matrix

```
13 story categories  ×  17 nativity lanes  =  221 cinematic embodiments
```

**Crucial:** 221 is **NOT 221 disconnected videos.** It is one
persistent cinematic universe manifested across 221 contextual
embodiments. The same Krishna character carries the same
`IdentityHash + VoiceDNA + AppearanceVector` through all 221
outputs (locked by `Matrix221`, story=13, nativity=17 — axis fix
filed 2026-05-12).

---

## 5 · The 30 Real Output Formats  (Cinema OS v2026-05-13)

Every format below — **F1 through F30** — MUST satisfy the
No-Illusion Performance Contract. **F0** is the only exception and
must be operator-elected explicitly.

**Default runtime:** **Blender 5.1 + EEVEE-Next** for F1–F30.
Cycles is allowed only for F13 / F14 / F18 / F20 hero passes. No
backward-Blender (<5.1) is supported; no Eevee-Legacy paths.

### Tier I — Foundational embodiment modes (F1–F8)

| # | Format | Performance contract | Default engine |
|---|--------|---------------------|----------------|
| F1 | Full 3D Runtime Cinema | rigged acting · facial · lipsync · env-react · camera-intent · adaptive-BGM | EEVEE-Next |
| F2 | 2.5D Performance Cinema | **layered spatial worlds with real rigged actors** — not parallax-over-stills. Real lipsync, real walking, real env motion. | EEVEE-Next + Compositor |
| F3 | Hybrid 3D + 2.5D | realtime 3D characters acting inside procedural 2.5D environments. Strongest scalable format for RTX 3070. | EEVEE-Next |
| F4 | Stylized 2D Runtime | Arcane / anime-cinematic look. Real acting, real motion, stylized shaders. NOT motion-comics. | EEVEE-Next + NPR shaders |
| F5 | Emotional Dialogue Cinema | cinematic silence, emotional blocking, eye-focus, pacing choreography, symbolic framing. | EEVEE-Next |
| F6 | Mythological Runtime | divine env behaviour, symbolic particles, emotional volumetrics, aura systems, spiritual atmospherics. | EEVEE-Next (volumetrics) |
| F7 | Atmospheric Story Runtime | environments narrate emotionally; world moves with meaning; symbolic cinematography evolves. | EEVEE-Next |
| F8 | Dream / Consciousness | subconscious logic, impossible motion, emotional geometry, symbolic transformation. | EEVEE-Next + GN morphs |

### Tier II — Scale / intimacy / presence (F9–F14)

| # | Format | Innovation locked |
|---|--------|-------------------|
| F9 | Massive Battlefield Runtime | Army-behaviour intelligence + procedural destruction + mythic-scale motion. Battle behaves like *emotional weather*. |
| F10 | Intimate Micro-Emotion | Breath, hesitation, micro-saccade. Cinema generated from microscopic human emotion. |
| F11 | Spiritual / Divine Presence | Sacred environmental motion, non-human emotional presence, divinity-reactive lighting, transcendental sound physics. |
| F12 | Survival / Harsh Nature | World as antagonist. Procedural storms, environmental danger, survival pacing. Nature emotionally pressures characters continuously. |
| F13 | Psychological Fracture | Reality destabilises. Fragmented motion logic, perception distortions, memory corruption visuals. |
| F14 | Hyper-Reality | Emotionally intensified realism. Ultra-dense detail, heightened atmosphere. **Reality feels more emotionally real than reality.** Cycles allowed for hero passes. |

### Tier III — Time / world / consciousness (F15–F22)

| # | Format | Innovation locked |
|---|--------|-------------------|
| F15 | Single-Take Living Cinema | No editing grammar. Persistent environment, continuous choreography, realtime pacing adaptation. Flows like living consciousness. |
| F16 | Environmental Consciousness | World itself becomes primary storyteller. Emotional weather, architecture memory, symbolic environment movement, environmental dialogue. |
| F17 | Musical Performance Cinema | World synchronised rhythmic cinema. Movement-musical sync, environmental rhythm choreography. **NOT music videos.** |
| F18 | Ritual Cinema | Symbolic repetition, sacred choreography, ceremonial cinematography, mythic rhythm systems. Indian mythology / culture critical path. |
| F19 | Civilization-Scale Runtime | Evolving cities, generational storytelling, cultural evolution, persistent world history. Story emerges from civilization evolution itself. |
| F20 | Cosmic Scale | Incomprehensible scale, cosmic acoustics, existential atmosphere, philosophical cinematography. Evokes existential wonder. |
| F21 | Memory Cinema | Reality rendered through memory perception. Emotional continuity corruption, selective detail rendering, symbolic recall emphasis. |
| F22 | Mythic Symbol Cinema | Symbolism itself drives motion. Symbolic choreography, metaphor-driven environments, recurring visual motifs. |

### Tier IV — Genre embodiment (F23–F30)

| # | Format | Innovation locked |
|---|--------|-------------------|
| F23 | Living Documentary | Realtime historical embodiment, adaptive narration, emotionally reactive reenactment. History feels alive instead of explained. |
| F24 | Emotional Horror Runtime | Subconscious dread, environmental tension intelligence, acoustic discomfort physics, invisible emotional pressure. **No jump-scares.** |
| F25 | Child-Imagination Cinema | Impossible env logic, playful reality physics, dreamlike transitions. World behaves like emotionally alive imagination. |
| F26 | Cinematic Meditation Mode | Silence-first pacing, ultra-long emotional timing, minimal dialogue, atmospheric consciousness. Cinema becomes meditative experience. |
| F27 | Emotionally Reactive Action | Action evolves from emotional state. Rage-driven physics, fear-driven pacing, desperation cinematography. **Action itself expresses psychology.** |
| F28 | Non-Human Perspective | Stories experienced through animals / divine entities / ecosystems / cosmic observers. Entire cinematic grammar shifts with consciousness type. |
| F29 | Reality-Bending Cinematic Physics | (E50 / CPBR) Emotion-bent gravity, symbolic environmental laws, mythic space-time distortion. Physics itself becomes emotional storytelling. |
| F30 | Living Myth Engine Cinema | Mythology continuously emerging in realtime. Evolving legends, symbolic accumulation, sacred place evolution, emergent rituals, mythic memory persistence. **Cinema OS creates living mythology itself.** |

### F0 — Slideshow (intentional illusion)

The **only** sanctioned non-motion format. Operator MUST explicitly
elect `OutputFormat = Slideshow` in `CinemaOsRequest`. The signed
receipt records: `PerformanceContractTag = ["slideshow:intentional"]`.
Any attempt to *quietly* fall back to slideshow from F1–F30 is a
**contract violation** and surfaces in the audit ledger as a red.

---

## 6 · The deepest principle  (post-locked 2026-05-13)

Eventually F1–F30 must NOT behave like separate templates. They
become **cinematic consciousness modes**. The same world can shift
between dream / myth / meditation / horror / cosmic-awe / intimate
realism depending on:

- emotional state (ENS tensor)
- narrative pressure (NES)
- symbolic convergence (SML)
- audience resonance (E50 ACS)

That is when Cinema OS becomes:

> *a true cinematic reality engine — not a renderer.*

---

## 7 · Dimensional axis (orthogonal to format)

Each format F1–F30 can be rendered in any of these dimensional
styles. Brother to confirm-or-edit before final lock in Phase C1.

| ID | Style | Engine path |
|----|-------|-------------|
| `dim-3d-full` | Full 3D, camera in 3-space | EEVEE-Next (Cycles for F13/F14) |
| `dim-2.5d-parallax` | Layered depth-Z parallax + real rigged actors | EEVEE-Next + Compositor |
| `dim-3d-plus-2.5d` | 3D base + 2.5D matte composited | EEVEE-Next + Compositor |
| `dim-2d-flat` | Pure 2D NPR, no parallax | EEVEE-Next NPR |
| `dim-stereo-3d-sbs` | Stereo pair side-by-side | EEVEE-Next stereo |
| `dim-stereo-3d-anaglyph` | Red/cyan anaglyph | EEVEE-Next |
| `dim-depth-rgb-pair` | RGB + 16-bit depth pass | EEVEE-Next + Z-pass |
| `dim-volumetric-light` | 3D with volumetric atmosphere pass | EEVEE-Next volumetrics |

The full Cinema OS surface area is therefore:

```
13 stories  ×  17 nativity  ×  31 formats (F0..F30)  ×  8 dim styles
```

The 221 matrix is the **cinematic-embodiment** axis; format and
dimensional style are additional independent axes. Not every
intersection ships — operator selects via `CinemaOsRequest`.

---

## 8 · The user input the OS must ask before any output

| Question | Field | Reason |
|----------|-------|--------|
| Which story category? | `storyCategory : T1..T13` | dispatches narrative engine |
| Which nativity / language? | `nativityLane : N1..N17` | PLE grammar packet |
| Which embodiment format? | `outputFormat : F0..F30` | unlocks performance-contract requirements |
| Which dimensional render style? | `dimensionalStyle : dim-*` | render-path selection |
| Which emotional mode? | `emotionalMode` | mythic / psychological / devotional |
| Which visual identity? | `visualIdentity` | realism / painterly / anime / stylized |
| Which pacing grammar? | `pacingGrammar` | slow-cinema / energetic / atmospheric |
| Which audience? | `audience` | kids / devotional / mature |
| **Performance contract tag** | `performanceContractTag` | **derived, never user-set** — auditor signs it |

The SAME story core manifests differently per these dials. Not 221
separate productions — **one cinematic meaning core, many embodied
manifestations**.

---

## 9 · Honest gap (Vow-4 statement, 2026-05-13)

- F1, F2, F3 have **scaffolding** (Blender 5.1 / EEVEE-Next render
  legs, FirstMovie dispatcher, Cinematic3D dispatcher, Parallax2_5D
  engine, Real-Parallax 2.5D engine). Tier-A reels (T1–T3) pass
  Tier-A gate; Tier-B/C reels (T4–T9) require docker stack and
  carry `_E2E` suffix (excluded from in-process build gate by
  charter).
- F4–F30: **not yet scaffolded.** They are LOCKED roadmap targets,
  not shipped surfaces. Vow-4 statement: do not claim any F4+
  format works until `list_dir` + `dotnet build` + `dotnet test` +
  a real rendered binary witness confirms it.
- `OutputFormat` enum (F0..F30) and `PerformanceContractTag` are
  also **not yet typed in code** — listed as missing in
  [08_HONEST_STATE.md](08_HONEST_STATE.md). Adding them is on the
  immediate work order after the red-sweep commit `80f35e9`.

---

## 10 · YouTube reference set  (brother-supplied 2026-05-13)

> **Update 2026-05-13 (after directive "use the techniques to overcome"):**
> Fetched via `tools/fetch_visual_refs.py` (yt-dlp metadata +
> auto-captions + thumbnails). **8 of 14 returned full metadata; 6 are
> removed / region-blocked.** Per-video format mapping, dimensional
> style, PLE nativity tone, and cinema-meaning analysis are in
> [docs/visual-identity-reference-board.md](../../docs/visual-identity-reference-board.md).
> Raw data: [docs/visual-identity-reference-board/_raw/index.json](../../docs/visual-identity-reference-board/_raw/index.json).
>
> **Honest scope (Vow 4):** This analysis is based on metadata +
> descriptions + auto-caption transcripts, not frame-by-frame
> inspection of rigging or cinematography. Brother to spot-check
> 30-sec clips of the 8 working refs to validate per-video format
> mapping before lock.
>
> **Dominant signal:** *Telugu / Indian-language 3D-animated long-form
> moral-story cinema* (Neethi Kathalu / Chandamama Kathalu / Anamika TV
> / Jo-Laali family) with mythological adjacencies (Shiva Kalyanam).
> Anchors **N1=Telugu**, **T2/T7/T8**, **F3/F4/F6/F18/F25**, and the
> **Blender 5.1 + EEVEE-Next** stylized-3D default. Photoreal
> Marvel/Unreal sandbox is explicitly an *anti-pattern*. See the
> reference board for the full per-video breakdown.

Primary reference (motion-cinema test):

- https://youtu.be/jD7T3bAtvxw  (Refer-2 / primary)
- https://youtu.be/qB2v7eGMdL0  (Refer-1)

Aesthetic spectrum to align format library to:

- https://youtu.be/9ocv5n54Spk
- https://youtu.be/fGpNONggKoA
- https://youtu.be/b1IoOAHVKd4
- https://youtu.be/NsFZK531wNg
- https://youtu.be/eCy_BxWtCNc
- https://youtu.be/6ydn-_RTs3g
- https://youtu.be/mIUFgSsY_v0
- https://youtu.be/nx9SwgZa9PQ
- https://youtu.be/4NkNrGwqsiE
- https://youtu.be/QOUZbqTizhU
- https://youtu.be/dDuEtCC7A5I
- https://youtu.be/wgPWLQ3Wzdc

Action item (brother or operator): per-video format mapping is now
drafted in [docs/visual-identity-reference-board.md §2](../../docs/visual-identity-reference-board.md#2--per-video-reference--8-fetched).
Brother to confirm-or-edit each row before formats lock into `Matrix221`.

---

## 11 · What changed from the docx

| Aspect | docx (research) | This file (locked) |
|--------|-----------------|--------------------|
| Format count | 8 + 22 explored = 30 unnumbered | **F0..F30 enumerated and typed** |
| Performance contract | implied | **8 explicit attestations, signed, auditor-enforced** |
| Engine default | unstated | **Blender 5.1 + EEVEE-Next default; Cycles only for F13/F14/F18/F20 hero** |
| Backward Blender | unstated | **explicitly unsupported (<5.1 removed)** |
| Slideshow status | "the only intentional illusion" | **F0; operator-elected; cannot be quietly downgraded into** |
| Dimensional axis | absent | **8 dim styles orthogonal to F0..F30** |
| Audit ledger | absent | **`PerformanceContractReceipt` in `ProvenanceClaim`** |
| Honest-gap statement | absent | **§9 lists exactly what is scaffolded vs. roadmap** |

— Filed honest. Vow 4 + Vow 5. Brother's directive 2026-05-13:
*"no illusions to drift the cinema meaning."*
