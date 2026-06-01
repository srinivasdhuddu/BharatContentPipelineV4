# 03 — The Output Matrix (13 × 17 = 221)

← Back to [AIM.md](./AIM.md)

## 1. The matrix

**13 story categories × 17 nativity lanes = 221 cinematic embodiments.**

Every cell of this matrix is a first-class output. There are no second-class cells. Nativity lanes are **cultural embodiments**, not translations of a master.

## 2. The 13 story categories (T1–T13)

| ID | Category |
|---|---|
| T1 | News short-form |
| T2 | Devotional reel |
| T3 | Motivational reel |
| T4 | Long-form storytelling |
| T5 | Podcast visualiser |
| T6 | Historical documentary |
| T7 | Krishna–Arjuna mythology |
| T8 | Kids runtime |
| T9 | Explainer |
| T10 | Filler cinematic |
| T11 | B-roll cinematic |
| T12 | Dream / hallucination |
| T13 | Hero-shot realism |

The T-axis is being superseded by the 9-dial taxonomy lock (see [14_TAXONOMY_9_DIALS.md](./14_TAXONOMY_9_DIALS.md)). T1–T13 remain valid until the dial migration is complete.

## 3. The 17 nativity lanes

Telugu, Hindi, Tamil, Kannada, Malayalam, Marathi, Bengali, Gujarati, Punjabi, Odia, Assamese, English-IN, Sanskrit, Urdu, Bhojpuri, Sinhala, Nepali.

Each lane carries its own:

- Performance Language Engine (PLE) grammar (E40).
- Phoneme inventory + viseme mapping.
- Voice catalogue (see [VoiceService](../src/VoiceService/About.md) + [IndicTtsService](../src/IndicTtsService/About.md)).
- Cultural-fidelity budget (privacy-budgeted nativity adaptation, see [10_INNOVATIONS_BEYOND_RESEARCH.md](./10_INNOVATIONS_BEYOND_RESEARCH.md)).
- Style profile resolution path (see [StyleService](../src/StyleService/About.md)).

## 4. The 30 output formats (F0 – F30)

| Tier | IDs | Description |
|---|---|---|
| Illusion (1) | F0 | Slideshow — **the only sanctioned cinematic illusion**. Operator must explicitly elect; cannot be silent fallback. |
| Tier I — foundational (8) | F1–F8 | Full 3D, 2.5D parallax, hybrid, stylised 2D, dialogue, mythological, atmospheric, dream / consciousness. |
| Tier II — scale / intimacy / presence (6) | F9–F14 | Massive battlefield, intimate micro-emotion, spiritual / divine, survival / harsh, psychological fracture, hyper-reality. |
| Tier III — time / world / consciousness (8+) | F15–F22 | Time-bending, persistent-world, memory-residue, mythopoetic, etc. |
| Reserved (8) | F23–F30 | Continuation slots; reserved for future embodiments. |

**Default runtime for F1–F30:** Blender 5.1 + EEVEE-Next.
**Cycles** is allowed only for the few hero-shot formats (T13 + select F13/F14/F18/F20 hero passes).

## 5. The 8 No-Illusion Attestations

Every non-F0 output carries **8 signed truth attestations**. Any failure forces a declared downgrade to F0 — never a silent slide-in.

| # | Attestation | What it means |
|---|---|---|
| 1 | `act` | Rigged character skeletal pose deltas frame-to-frame — not image interpolation. |
| 2 | `walk` | Real pose curves (root motion + foot IK), never image-space morph. |
| 3 | `react` | Character state responds to dialogue + environment. |
| 4 | `lipsync` | Phoneme-driven shape-key blending. |
| 5 | `env-react` | Environmental parameters shift with narrative state. |
| 6 | `camera-intent` | DCA (Dynamic Cinematic Attention) authored motion. |
| 7 | `bgm-adaptive` | Music intensity / instrumentation shifts at scored beats (ESP). |
| 8 | `vfx-contextual` | VFX triggered by emotional state (RVI), not stamped in post. |

Each attestation is a field in the signed `PerformancePlan` receipt. Tampering with any breaks the bundle hash.

## 6. The truth ladder

A given output is one of:

1. **Real-cinema** — all 8 attestations pass + visual gate + reflective critique pass.
2. **Declared slideshow (F0)** — operator explicitly accepted illusion; honest disclosure in receipt.
3. **Refusal** — any attestation failure that operator does not downgrade ends in a signed refusal record. **No silent degradation.**

This is why Status enums on every artefact are **signed into canonical JSON** — see [10_INNOVATIONS_BEYOND_RESEARCH.md](./10_INNOVATIONS_BEYOND_RESEARCH.md), innovation #2.

## 7. Cross-cell identity

A character (e.g. Krishna) rendered in T7 Telugu and T7 Hindi must terminate at the **same** `Character.NodeId` in the PCDU content-addressed DAG. The nativity lane changes the embodiment (voice, gestures, idiom), never the identity. See [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md) claim #11.

## 8. Why 221, not 30 or 1700

- **More than 30** (story count alone): a Telugu kids show is not a Hindi kids show with subtitles. Nativity must be first-class.
- **Less than 1700** (story × nativity × format): formats are output **modes** of a (story, nativity) embodiment, not separate cells. The same `PerformancePlan` can render in F1 and F4 deterministically.

221 is the **identity surface**. The format axis is the **expression surface** on top of it.
