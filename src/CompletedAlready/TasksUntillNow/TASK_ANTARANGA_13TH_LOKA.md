# TASK — Antaranga · the 13th Loka (inner-world spatial primitive)

| Field | Value |
|---|---|
| Source | `CompletedAlready/ParentChildAllign/003_ANTARANGA_HANDOVER.md` (child handover, surrendered to parent 2026-05-21) |
| Recovered into | this task — content otherwise not present in [`BharatCinemaOSAIM/`](../../BharatCinemaOSAIM/) |
| Where | new `Runtime.World.V1.Antaranga` + extension of [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) (worlds-as-souls) |
| Phase | F (after SIL engines 1-6 + Interactive Worlds + Character Soul-Bundles ship) |
| % complete | **0 %** |
| Verdict | **NOT ACHIEVED** (novel concept; never authored as code) |
| IP defensibility | **medium-high** (per [`004_PATENT_HANDOVER.md`](#patent-strategy-reference)) — soul-bound spatial inheritance is novel |

## 1. The invention in one line

> **Twelve worlds are places. The thirteenth is inside the character. Render the resonance, not just the environment.**

`Antaranga` (Sanskrit: *inner space*) is a **virtual environment data structure bound by reference to a character identity record**, whose geometry, lighting timeline, and populated entities are **procedurally derived from the character's signed resonance history**.

It is **not** a 14th format. It is the **substrate** that makes 8 of the F0-F30 formats actually executable.

## 2. The 13 Lokas (worlds-as-souls)

Twelve are places. The thirteenth is the invention.

| # | Loka | Rasa-dominant | Function |
|---:|---|---|---|
| 1 | Vrindavan | sringara + bhakti | divine pastoral, longing, leela |
| 2 | Ayodhya | veera + shanta | royal-righteous order |
| 3 | Kurukshetra | raudra + veera | war-dharma test |
| 4 | Mathura | hasya + raudra | urban-political |
| 5 | Himalaya | shanta + adbhuta | ascetic-mystic peaks |
| 6 | Kailasa | shanta + adbhuta | cosmic-meditative throne |
| 7 | Vaikuntha | bhakti + shanta | paradise-eternal |
| 8 | Lanka | raudra + bhayanaka | demonic-grandeur |
| 9 | Patala | bhayanaka + raudra | underworld-shadow |
| 10 | Vana (forest) | karuna + adbhuta | wilderness-trial |
| 11 | Grama (village) | hasya + bhakti | rural-warmth |
| 12 | Utsava (festival square) | hasya + sringara | celebration-rhythm |
| **13** | **Antaranga** | **any, recursive** | **mind-as-architecture, the character's inner world** |

## 3. The world soul-bundle (parallels character soul-bundle)

```
loka_vrindavan/
├── hdri/{dawn,noon,dusk,night}.exr
├── geometry/{ground,kadamba_tree,yamuna_river}.glb
├── geometry/procedural_scatter.json
├── shaders/rasa_modulators.json
├── ambient_audio/{shanta_layer,sringara_layer}.wav
├── ambient_audio/crossfade_rules.json
├── soul_manifest.json
└── soul_bundle.sig
```

`soul_manifest.json` schema (worlds):

```json
{
  "soul_class": "loka",
  "soul_id": "vrindavan",
  "rasa_dominance": { "sringara": 0.6, "bhakti": 0.3, "hasya": 0.1 },
  "rasa_forbidden": { "bibhatsa": true, "bhayanaka": true },
  "camera_grammar_default": "low_warm_tracking",
  "lighting_grammar": "warm_gold_pre_sunset",
  "ambient_modulation": "yamuna_water + bansuri + cowbells",
  "season_default": "spring",
  "diurnal_cycle_min": 7.0,
  "soul_affinity": {
    "krishna":  0.99,
    "radha":    0.99,
    "yashoda":  0.98,
    "ravana":   0.00
  },
  "max_concurrent_souls": 60,
  "supports_antaranga_descent": false
}
```

**Refusal as engineering feature:** `soul_affinity[ravana]=0.00` means the system **refuses** to render Ravana inside Vrindavan and writes the refusal to a signed audit ledger. No-Illusion at the semantic boundary (couples to [`TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md`](./TASK_OUTPUT_FORMATS_AND_NO_ILLUSION.md)).

## 4. Antaranga in detail (the 13th)

### 4.1 The rule

Antaranga is **bound to a parent soul**. There is no free-standing Antaranga.

```json
{
  "soul_class": "loka",
  "soul_id": "antaranga:arjuna",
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

Entering an Antaranga does **not** load a static HDRI. It procedurally generates the loka from the parent soul's `resonance_state.json`:

- Parent's recent `rasa_history` → lighting timeline.
- Parent's `relationships` → walking figures.
- Parent's unresolved verbs (blocked by rasa thresholds) → **shadows** in the space.
- Second character entering an Antaranga requires explicit `soul_affinity_special.antaranga_descent` permission (e.g. Krishna entering Arjuna's pre-Gita Antaranga).

### 4.2 Worked example: pre-Gita Arjuna's Antaranga

- **Lighting:** shifting between karuna mist-silver and bhayanaka indigo-night (his recent rasa history).
- **Walking figures:** Bhishma (gentle, distant, depth 0.85), Drona (closer, demanding, depth 0.90), young cousins (laughing, pre-war, marked `now_enemy=true`).
- **Shadows:** bow refusing to be lifted (unresolved `pickup_bow` verb, blocked by `veera < 0.5`).
- **Time:** slowed to 0.25× (perceptual reality of doubt).

When Krishna enters the space (via `antaranga_descent` permission), the lighting rebalances toward `shanta`. **The Gita IS the rebalancing process, frame by frame. The render IS the philosophy.**

## 5. Why this matters — 8 of the F0-F30 formats become executable

| Format | What Antaranga unlocks |
|---|---|
| F8 Dream / Consciousness | Antaranga is this format with first-class soul binding |
| F13 Psychological Fracture | Antaranga with negative rasa_dominance + time_scale > 1 |
| F18 Ritual Cinema | Antaranga overlay during chant — devotee sees deity inside devotee |
| F21 Memory Cinema | Antaranga driven by `rasa_history` past entries |
| F22 Mythic Symbol Cinema | "shadows = unresolved verbs" IS symbolic embodiment |
| F28 Non-Human Perspective | Antaranga bound to a non-human soul |
| F29 Reality-Bending Physics | `physics_overrides` is exactly what CPBR needs |
| F30 Living Myth Engine | Cinematic Discovery loop explores Antaranga space → new myths emerge |

## 6. Acceptance criteria

- `Runtime.World.V1.WorldSoulManifest` sealed record + canonical-JSON + Blake2b-256 + RSA-signed.
- 12 static loka soul-manifests authored (Vrindavan, Ayodhya, …, Utsava).
- `Runtime.World.V1.Antaranga.AntarangaScene` sealed record — `(ParentSoulRef, ResonanceStateSnapshot, GeometryGenerator, CameraGrammar, PhysicsOverrides, CanonicalHash, Signature)`.
- `AntarangaGenerator.Derive(ResonanceState, NativityLane) → AntarangaScene` pure-static + deterministic + signed.
- Permission check: `WorldKernel.PermitEntry(soul_id, loka_id) → PermissionVerdict` consults `soul_affinity` table; refusal is signed.
- Reason-trace `Ns = "runtime.world.v1.antaranga.<axis>"`.

## 7. Falsifying gates

- **Spatialization-readability gate (A-1):** render Arjuna's pre-Gita Antaranga + baseline "generic dream sequence." 60 mythology-literate viewers describe the character's emotional state in one sentence. Hypothesis: Antaranga descriptions match `resonance_state` rasa history significantly better than baseline (chi-squared p < 0.01). Failure → kill the construct.
- **Soul-grounding gate (A-2):** two Antaranga renders of Arjuna, identical except one has `resonance_state` empty. 60 viewers pick which is more emotionally specific. Hypothesis: full-history version wins ≥ 70%.
- **Refusal-ledger gate:** attempt to render Ravana inside Vrindavan → render is **refused**, refusal record written to signed audit ledger; tamper any field of the refusal record → verify fails.
- **Antaranga-binding gate:** attempt to instantiate a free-standing Antaranga without `parent_soul_ref` → build failure (analyzer test).
- **Determinism gate:** same `(parent_soul_id, resonance_state_hash, seed, kernel_version)` → byte-identical Antaranga geometry generator output on machines A and B.

## 8. Cost (paper estimate)

| Work | Where | Effort |
|---|---|---:|
| Author 12 static loka soul-manifests | `shared/prompt_library/lokas/` | 1.5 days |
| Author Antaranga schema + procedural generator stub | new `Runtime.World.V1.Antaranga` | 1 day |
| Add `LokaSoul` reader to World engine | parent | 1 day |
| Wire `antaranga_descent` permission check into UPC | parent | 0.5 day |
| Falsifiability gate A-1 (one Antaranga render) | tests/ + GPU lane | 0.5 day |
| **Total** | | **~4.5 days** |

## 9. What this task deliberately does NOT do

- Does **not** add a 14th-30th loka. Twelve places + one inner-world is the right number.
- Does **not** make Antaranga universal — it is **bound to a parent soul**, always.
- Does **not** add a 31st format. Antaranga is a **substrate** for the 8 existing formats listed above.
- Does **not** override determinism. Inputs in → byte-identical Antaranga out (constraint #1 of the SIL determinism contract — see [`TASK_SIL_SCENE_INVENTION_LAYER.md`](./TASK_SIL_SCENE_INVENTION_LAYER.md)).

## Patent strategy reference

Per `CompletedAlready/ParentChildAllign/004_PATENT_HANDOVER.md` (now folded into this task):

> *"A virtual environment data structure bound by reference to a character identity record, wherein the environment's geometry, lighting timeline, and populated entities are procedurally derived from the character's persistent emotional history record, and wherein ingress of a second character into said environment requires explicit permission per a soul-affinity table."*

Defensibility: **medium-high**. Recommended path: **defensive publication** (paper) rather than provisional patent. Patent strategy is brother's call; this task ships engineering regardless of legal route.

## One-line takeaway

> Twelve worlds are places. The thirteenth is inside the character. Render the resonance, not just the environment.
