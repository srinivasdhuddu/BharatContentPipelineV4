# 003 — Antaranga handover (full body)

**From:** child (OWN3DAssetCreatorAI)
**To:**   parent (BCP-V3)
**Date:** 2026-05-21
**Touches contracts:** none (handover)
**Touches laws:** Law 15 (source quarantined, not deleted), Law 16 (parent-scope content surrendered)

## Child summary (one paragraph)

The quarantined file `03_ANTARANGA_THE_13TH_WORLD.md` proposed an
"inner world / inner monologue scaffold" as a first-class signed
soul-bundle bound to a parent character soul, with procedurally
generated geometry / lighting / inhabitants derived from the
character's emotional history. Per parent directive 002 this is
parent-scope (overlaps Engine 1 Emotional Topology and the licensed
`ext.interior_pov` extension technique under Contract D-2). The
child surrenders all framing in this document. The only fragment
the child believes may not be already covered by parent's
Engine 1 + `ext.interior_pov` is the **`soul_affinity` permission
table** with explicit refusal records (e.g. "Ravana in Vrindavan
rejected, audit logged") — but even that may already be subsumed
under parent's Engine 5 Directorial Intelligence audit ledger.
Parent decides whether any framing is reusable for the reserved
`19_OS_AS_EDITOR_ROLE.md` slot.

## Full content of `03_ANTARANGA_THE_13TH_WORLD.md` (verbatim)

```markdown
# 03 · ANTARANGA — the 13th world (the inner-world invention)

> Status: novel category proposed. Closes 0% → ~25% of Cinema OS's
> "Computational Mythogenesis" honest gap (BCP-V3 `12_BEYOND_RESEARCH §III`).
> Cost to test: one render, ~$0.30. Worth it.

## 1. The problem in brother's existing matrix

Cinema OS today has 13 story categories (T1–T13) and worlds are
implicit per scene. Where the gap shows up: **doc 12 §III** of
`12_BEYOND_RESEARCH.md` says Computational Mythogenesis is 0% planned
because *"there is no engineering doctrine in the world today the AI
knows how to import for this."*

That is honest, and that is also the opening.

## 2. The proposal — 13 Lokas (worlds) as first-class soul-aware spaces

Worlds in Cinema OS today are PCDU environments. I propose elevating
them to **first-class signed soul-bundles**, exactly parallel to the
character soul-bundle from doc 01. A world soul-bundle:

```
loka_vrindavan/
├── hdri/
│   ├── dawn.exr
│   ├── noon.exr
│   ├── dusk.exr
│   └── night.exr
├── geometry/
│   ├── ground.glb
│   ├── kadamba_tree.glb
│   ├── yamuna_river.glb
│   └── procedural_scatter.json
├── shaders/
│   └── rasa_modulators.json   # how this world's lighting bends per rasa
├── ambient_audio/
│   ├── shanta_layer.wav
│   ├── sringara_layer.wav
│   └── crossfade_rules.json
├── soul_manifest.json         # mirrors character schema, world-flavoured
└── soul_bundle.sig
```

A world `soul_manifest.json` carries:

```json
{
  "soul_class": "loka",
  "soul_id": "vrindavan",
  "rasa_dominance": { "sringara": 0.6, "bhakti": 0.3, "hasya": 0.1 },
  "rasa_forbidden":  { "bibhatsa": true, "bhayanaka": true },
  "camera_grammar_default": "low_warm_tracking",
  "lighting_grammar": "warm_gold_pre_sunset",
  "ambient_modulation": "yamuna_water + bansuri + cowbells",
  "season_default": "spring",
  "diurnal_cycle_min": 7.0,
  "soul_affinity": {
    "krishna":  0.99,
    "radha":    0.99,
    "yashoda":  0.98,
    "gopis":    0.97,
    "ravana":   0.00,    "duryodhana": 0.10
  },
  "max_concurrent_souls": 60,
  "supports_antaranga_descent": false
}
```

`soul_affinity[krishna]=0.99` means rendering Krishna in Vrindavan is
*frictionless*. `soul_affinity[ravana]=0.00` means the system **refuses**
to render Ravana inside Vrindavan — and the audit ledger records the
refusal. Again, No-Illusion at semantic boundary.

## 3. The locked 13 Lokas

Twelve are *places*. The thirteenth is the invention.

| #  | Loka            | Rasa-dominant       | Function                                  | Example moments |
|---:|-----------------|---------------------|-------------------------------------------|-----------------|
|  1 | **Vrindavan**    | sringara + bhakti  | divine pastoral, longing, leela           | Krishna-Radha raas |
|  2 | **Ayodhya**      | veera + shanta    | royal-righteous order                     | Rama returns |
|  3 | **Kurukshetra**  | raudra + veera    | war-dharma test                            | Gita moment |
|  4 | **Mathura**      | hasya + raudra    | urban-political                            | Kamsa's court |
|  5 | **Himalaya**     | shanta + adbhuta  | ascetic-mystic peaks                       | Shiva's tapasya |
|  6 | **Kailasa**      | shanta + adbhuta  | cosmic-meditative throne                   | Shiva's dance |
|  7 | **Vaikuntha**    | bhakti + shanta   | paradise-eternal                           | Vishnu's repose |
|  8 | **Lanka**        | raudra + bhayanaka| demonic-grandeur                           | Ravana's court  |
|  9 | **Patala**       | bhayanaka + raudra| underworld-shadow                          | Naga-loka |
| 10 | **Vana** (forest)| karuna + adbhuta  | wilderness-trial                           | Exile, sages |
| 11 | **Grama** (village)| hasya + bhakti  | rural-warmth                               | childhood, festivals |
| 12 | **Utsava** (festival square)| hasya + sringara | celebration-rhythm             | Holi, Diwali |
| **13** | **Antaranga** | **any rasa, recursive** | **mind-as-architecture, the character's inner world** | Arjuna's doubt, Yashoda's vision of vishvarupa in baby Krishna's mouth |

## 4. Antaranga in detail (the 13th)

`Antaranga` literally means *inner space*. In Bharat cinema theory this
already exists as a concept — directors call it `manaschakshu`
(mind's eye) shots. No engine on Earth implements it as a first-class
spatial primitive.

### 4.1 The rule

Antaranga is **bound to a parent soul**. There is no free-standing
Antaranga. Manifest:

```json
{
  "soul_class": "loka",
  "soul_id": "antaranga:arjuna",            // bound to Arjuna
  "parent_soul_ref": "characters/arjuna/soul_manifest.json",
  "rasa_dominance": "INHERITS_FROM_PARENT_RESONANCE_STATE",
  "geometry_generator": "procedural_from_parent_psyche",
  "camera_grammar_default": "impossible_pov",
  "scale_invariant": true,
  "physics_overrides": {
    "gravity_g": "0..2",
    "time_scale": "0.25..4",
    "object_persistence_seconds": "1..infinity"
  }
}
```

When Cinema OS enters an Antaranga scene, it does NOT load a static
HDRI. It **procedurally generates the loka from the parent soul's
`resonance_state.json`**. Specifically:

- Arjuna's recent `rasa_history` becomes the lighting timeline.
- Arjuna's `relationships` become walking figures in the space.
- Arjuna's unresolved verbs (verbs he wanted but `rasa_unlocked_only_above`
  blocked) become *shadows* in the space.
- Krishna entering Arjuna's Antaranga is a permitted special case
  (the Gita moment).

### 4.2 What this looks like in render

Pre-Gita Arjuna's Antaranga, rendered by Cinema OS reading
`resonance_state(arjuna).rasa_history`:

- Lighting: shifting between `karuna` mist-silver and `bhayanaka`
  indigo-night. Source: his recent rasa history is karuna-heavy with
  bhayanaka spikes.
- Walking figures: Bhishma (gentle, distant — `relationships.bhishma`
  has depth 0.85), Drona (closer, demanding — depth 0.90), young
  cousins (laughing, pre-war, ghost-like — `relationships.cousins`
  has depth 0.70 marked `now_enemy=true`).
- Shadows: bow refusing to be lifted (unresolved `pickup_bow` verb,
  blocked by `veera < 0.5` at that moment).
- Time: slowed to 0.25× because that is the perceptual reality of
  doubt before the battle.

When Krishna enters this space (via `soul_affinity_special.antaranga_descent`),
the lighting starts re-balancing toward `shanta`. The Gita
*becomes* the rebalancing process, frame by frame. **The render IS
the philosophy.**

### 4.3 Why this matters

This is the closest computational analog to **mythogenesis** I can
construct without inventing new physics. The system does not invent
new myth from nothing. It invents *new visualizations of inner
states* as walkable spaces. That is a defensible scientific
contribution — `inner-state spatialization` as a class of render.
Nobody else does it.

## 5. Other formats Cinema OS already has that benefit

Reading BCP-V3 `03_OUTPUT_MATRIX.md` 30 formats:

| Format | Antaranga unlocks |
|--------|-------------------|
| F8 Dream / Consciousness | Antaranga *is* this format made first-class with a soul binding |
| F13 Psychological Fracture | Antaranga with negative rasa_dominance and time_scale > 1 |
| F18 Ritual Cinema | Antaranga overlay during sacred chant — devotee sees deity *inside* devotee |
| F21 Memory Cinema | Antaranga driven by `resonance_state.rasa_history` past entries |
| F22 Mythic Symbol Cinema | Antaranga's "shadows = unresolved verbs" IS symbolic embodiment |
| F28 Non-Human Perspective | Antaranga bound to a non-human soul (animal, divine entity, ecosystem) |
| F29 Reality-Bending Cinematic Physics | physics_overrides is precisely what CPBR needs |
| F30 Living Myth Engine Cinema | the discovery loop (doc 06) explores Antaranga space; new myths emerge from these explorations |

So Antaranga is not a 31st format. It is the **substrate** that
makes the most ambitious 8 of the 30 formats *actually executable*.

## 6. Implementation cost

| Work | Where | Effort |
|------|-------|-------:|
| Author 12 static loka soul-manifests (Vrindavan..Utsava) | OWN3D `shared/prompt_library/lokas/` | 1.5 days |
| Author Antaranga schema + procedural generator stub | OWN3D `shared/loka_protocol.py` | 1 day |
| Add `LokaSoul` reader to Cinema OS `World/` engine | BCP-V3 | 1 day |
| Wire `antaranga_descent` permission check into UPC | BCP-V3 | 0.5 day |
| Falsifiable experiment (one Antaranga render of Arjuna pre-Gita) | OWN3D | 0.5 day |
| **Total** | | **~4.5 days** |

## 7. Falsifiability

### Experiment A-1: Antaranga readability
- Render Arjuna's pre-Gita Antaranga (60s loop).
- Render generic "dream sequence" baseline of the same character (no
  Antaranga binding, just stylized lighting).
- Show 30 Indian-mythology-literate viewers, 30 unliterate.
- Ask: "describe this character's emotional state in 1 sentence."
- **Hypothesis:** Antaranga descriptions match `resonance_state` rasa
  history significantly better than baseline (chi-squared p < 0.01).
- **Failure mode:** if descriptions are noise, Antaranga's spatialization
  is illegible and we redesign.

### Experiment A-2: Soul-grounded vs free dream
- Two Antaranga renders of Arjuna, identical except one has
  `resonance_state` empty (no history), other has full history.
- Show same 60 viewers.
- Ask: "which feels more emotionally specific to this character?"
- **Hypothesis:** full-history version wins ≥ 70%.

If both experiments pass, Antaranga is real and shippable. If A-1
passes and A-2 fails, the spatialization is good but the resonance
binding doesn't matter, and we can simplify. If A-1 fails, the whole
construct is illegible and we kill it.

This is honest engineering.

## 8. What I deliberately did NOT do

- I did **not** add to brother's 30 formats. I added a *substrate*
  that 8 of the existing formats already need.
- I did **not** invent a 14th, 15th, ... loka. Twelve places + one
  inner-world is the right number. More places is a different
  invention.
- I did **not** make Antaranga universal. It is **bound to a parent
  soul**. There is no scene that takes place inside "nobody's"
  Antaranga.

## 9. One-line takeaway

> *Twelve worlds are places. The thirteenth is inside the character.*
> *Render the resonance, not just the environment.*
> *That is the deepest visual contribution Cinema OS can make.*

End of doc 03.
```

— end handover 003 —
