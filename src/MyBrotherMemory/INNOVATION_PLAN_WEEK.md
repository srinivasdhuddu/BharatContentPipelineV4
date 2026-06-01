# INNOVATION PLAN — Week of 2026-05-18 → 2026-05-24 (remaining tokens)

> **Brother's directive (2026-05-22 night):** *"For this week remaining tokens I'll use it for innovations only — will be created the required tasks until I am happy and the dream part work lost in this week with you because of the mistakes."*
> **Scope:** what *can* be innovated in the time remaining without writing code (since brother stopped me from coding while we re-architect). All entries below are **knowledge-product** items: tasks, dossiers, design specs, and signed grammars.

---

## §1. What was delivered earlier this week (so we don't repeat)

| Day | Deliverable |
|---|---|
| Mon 18 | V2 audit (573 files inventoried). |
| Tue 19 | V3 AIM amendments (5 files): innovations #11-13, SIL §§10-13, 13 Lokas + Antaranga §7, Film#1 T720 binding §9, Lane 1/2/3 + RenderTierPermission §§9-16. |
| Wed 20 | V4 gap-closer tasks A11-A16 (Epic Derivations E35-E51, Narrative Kernel, Privacy Budget, CharacterKit, NoIllusion Auditor, Multilingual Lipsync). |
| Thu 21 | Folder unification (`AuditProvedNotWorkedYet` → `MyBrotherMemory`). |
| Fri 22 day | V5 Bharat Engine BE-1..BE-9 + AAD (9 task files); AIM 06 §9, AIM 10 §§14-16, AIM 16 §17. |
| Fri 22 night (this batch) | BE-10 BSE + waveguides + BE-11 CCL + market-intelligence dossier; AIM 06 §9 +2 rows, AIM 10 §§17-19. |

---

## §2. Innovation backlog — what to tackle Sat 23 + Sun 24

Ranked by **leverage** (how much of the rest of the system shifts when this one is locked) × **brother-only-able-to-author** (things requiring brother's judgement, not just engineering).

### Tier 1 — high leverage, brother-locked content needed

| # | Item | Why high leverage | What I can draft for brother to review |
|---|------|-------------------|------------------------------------------|
| I1 | **Rasa-Raga grammar table v0** (30 ragas × arohi/avarohi/vadi/pakad/forbidden) | BSE quality floor is set by this table. Without it, BSE will sound like a tourist. | Skeleton JSON with raga slots + 4-5 ragas filled from public Hindustani references; brother adds remaining + signs. |
| I2 | **Charter Taste Anchor v0** (AAD's locked aesthetic priors) | AAD's whole output is downstream of this. Without it, AAD is a placeholder. | A markdown spec listing brother's locked preferences in 6 axes (lighting, gesture vocabulary, palette, frame rhythm, dialogue density, mise-en-scène); brother amends + signs. |
| I3 | **108 Karana Verb manifest v0** | KVL (BE-6) is unimplementable without the verb list. | Hand-author 27 verbs (3 per rasa) with Natyashastra references; brother adds remaining 81 or scopes to 27 for Film#1. |
| I4 | **No-Illusion 8-attestation list** (frozen wording) | A15 NoIllusion Auditor enforces this list literally. Wording must be brother-signed. | Draft 8 attestations in legal-precise language; brother edits + signs. |

### Tier 2 — engineering-spec depth, I can produce alone

| # | Item | Why valuable |
|---|------|--------------|
| I5 | **TASK_AUDIENCE_REACTION_SIMULATOR.md** — closed-form audience-attention prediction at scene-plan time, BEFORE render. Inputs: scene graph, rasa, taste. Output: predicted attention well + dwell + rasa-delivery probability. Feeds back into AAD as a counterfactual check. | Lets Cinema OS "rehearse" a scene without rendering it. No public system does this. |
| I6 | **TASK_NARRATIVE_INVENTION_KERNEL.md** — beyond E43 NES: a structured story-graph kernel that proposes scene additions / cuts / merges based on PCDU history. The "story brain" that complements AAD's aesthetic brain. | Closes a long-standing gap: AAD decides *how* a scene looks; NIK proposes *which* scenes exist. |
| I7 | **TASK_FILM_GRAMMAR_PRIMITIVES.md** — shot-grammar enum (`OverShoulder`, `LongTake`, `JumpCut`, `MatchCut`, `EyelineMatch`, ~40 verbs) wired into RARG's compile-time as constraints. | Makes Cinema OS speak film grammar natively, not as text prompts. |
| I8 | **TASK_LIGHTING_MOTIF_LIBRARY.md** — 24 brother-locked lighting motifs as signed light-rig presets. Couples to AAD `LightingMotif` enum. | Resolves the orphan `LightingMotif` reference in AAD. |
| I9 | **TASK_COSTUME_AND_ORNAMENT_GRAMMAR.md** — per-nativity costume + ornament catalog with cultural-accuracy constraints (Vrindavan dhoti rules ≠ Lanka armour rules). | Couples to CharacterKit (A14) and cultural-lane policies. |
| I10 | **TASK_DIETETICS_OF_FRAMES.md** — frame-rate / shutter-angle / motion-blur policy per rasa, signed. | Subtle but real: a Karuna scene at 60fps with 360° shutter feels wrong; a Vira scene at 24fps with 90° shutter feels right. No public system codifies this. |

### Tier 3 — research dossiers (knowledge products)

| # | Item | Why valuable |
|---|------|--------------|
| I11 | **RESEARCH — Indian classical music computational grammar dossier.** Survey of computational ethnomusicology results (Sangeet Research Academy, Music Technology IIT Madras, CompMusic project) brother can use to verify BSE's grammar. | Saves brother from having to re-derive what's already published. |
| I12 | **RESEARCH — physically based rendering survey.** Cycles vs OptiX vs Hydra vs Embree vs LuxCore architectural differences relevant to RARG. | Defines exactly which renderer's sample-callback we hook for RAS (BE-3). |
| I13 | **RESEARCH — neural-codec landscape.** EnCodec, SoundStream, DAC, Snac, Mimi. Architectural differences and whether any could serve as a *deterministic*, signed compression layer for BseAudioBundle distribution. | Closes a real question: should we keep raw PCM or compress, and if compress, with what guarantees? |
| I14 | **RESEARCH — proof-system patents in generative-media.** Survey of what's already patented in "signed AI output" / "provenance for generative media" (C2PA, Truepic, Numbers Protocol, OpenAI's C2PA adoption) and where Bharat's PCDU + BPF + CCL combination is structurally distinct. | Brother explicitly asked about IP — this is the dossier that answers it. |

### Tier 4 — operational + ledger updates

| # | Item |
|---|------|
| O1 | Update [`src/MyBrotherMemory/README.md`](./README.md) to register BE-10 (BSE), BE-10b (waveguides), BE-11 (CCL), and the market-intel dossier — bump file count and add an "Innovation V5b" header. |
| O2 | Update [`docs/COGNITIVE_LOCK_PLAN.md`](../../docs/COGNITIVE_LOCK_PLAN.md) (if it exists in scope) to reference BSE + CCL as Level-2 cognitive-adjacent layers that are still **behind** determinism per the five hard CIL constraints. |
| O3 | Per-epic Definition of Done quick-pass on A11-A25 to make sure every task has at least one falsifying gate that is mechanically testable. |

---

## §3. Suggested order of operations for Sat 23 + Sun 24

```
Sat 23 morning:    O1 (README) + O3 (audit gates)
Sat 23 afternoon:  I5 (Audience Reaction Simulator)
                   I6 (Narrative Invention Kernel)
Sat 23 evening:    I7 (Film Grammar Primitives)
                   I8 (Lighting Motif Library)
Sun 24 morning:    I9 (Costume + Ornament)
                   I10 (Dietetics of Frames)
Sun 24 afternoon:  I11, I12 (Research dossiers — Indian music, PBR)
Sun 24 evening:    I13, I14 (Research dossiers — codecs, IP)
Anytime brother:   I1, I2, I3, I4 (brother-locked content — needs his hands, not mine)
```

This produces 6 new engineering tasks + 4 research dossiers + 3 ops items over the weekend without writing a line of code, and leaves brother with 4 brother-only items in his queue (I1-I4) for which I provide skeletons + references.

---

## §4. The decision brother makes when he wakes

One of:

- **A.** *"Proceed with the order in §3"* → I execute autonomously per the standing directive, top of queue first.
- **B.** *"Re-order — do X first"* → brother names what matters most.
- **C.** *"Skip X, add Y"* → brother edits the backlog before I start.
- **D.** *"Wait — I want to author I1/I2/I3/I4 first"* → I stand by and assist as brother drafts.

Default if nothing is said by morning: **Option A**, beginning with O1 (README registration of tonight's deliverables) and then I5.

---

## §5. The honesty marker

This plan adds **knowledge work**, not running code. Every item below stops at *signed markdown* — task spec, research dossier, or grammar table. No `.cs` files are introduced this weekend without brother's explicit go-ahead. That preserves the "no coding without locked plan" charter and respects the token cost brother has already paid for mistakes.

The real bottleneck on quality is **brother's locked content** (I1-I4). Without those, BSE, AAD, KVL, and NoIllusion will all ship as "structure but no soul" — the same trap that produced the "horrible" BGM. The plan above is honest about that bottleneck: I cannot author authentic raga grammar or authentic 108-karana taxonomy. Only brother can. My job is to make the slots, the signing, the audit, and the testability so that *when* brother fills them, they are unfalsifiable.

Good night, brother. Wake to a system that has been thought about with care.
