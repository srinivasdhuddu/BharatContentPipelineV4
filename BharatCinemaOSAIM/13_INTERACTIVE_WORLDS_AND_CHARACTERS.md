# 13 â€” Interactive Worlds and Characters

â† Back to [AIM.md](./AIM.md)

This file specifies how **worlds react** and how **characters act**. Both are first-class runtime concerns, not post-production touch-ups.

---

## Â§1. World reactivity grammar

A world in Cinema OS exposes a set of **reaction handles**. The Environment Runtime listens to the ENS tensor and writes to these handles deterministically.

### Reaction handles (initial 8)

| Handle | Triggered by | Effect |
|---|---|---|
| `wind.intensity` | ENS.tension, ENS.fear | Particles, hair, cloth, leaves respond |
| `fog.density` | ENS.grief, ENS.mystery | Geometry-Nodes volumetric fog |
| `light.tilt` | ENS.awe, ENS.divinity | Light Linking + colour-temperature shift |
| `audio.bed` | ENS overall | Acoustic Runtime swaps motif and instrumentation |
| `particle.dust` | ENS.urgency, ENS.fight | Combat dust, foot dust, rising mote count |
| `time.dilation` | ENS.peak (any axis) | ETS-driven frame-time scale |
| `surface.wetness` | ENS.grief, ENS.melancholy | Material parameter (PBR roughness + normal map blend) |
| `divinity.aura` | ENS.divinity (specific character) | Light Linking + halo geometry visibility |

### Contract

```csharp
public sealed record WorldReactionState(
    BeatId BeatId,
    IReadOnlyDictionary<WorldHandle, double> Values,   // rounded to 1e-6
    string ReasonTrace,                                // VL.cog.env.<axis>
    byte[] CanonicalHash,
    byte[] Signature
);
```

Each beat in a `PerformancePlan` carries a `WorldReactionState`. The Environment Runtime renders the state to Blender params via emitted Python.

### Emotion â†’ world mapping (worked)

| Emotion (ENS axis â‰¥ 0.7) | Handles affected |
|---|---|
| Fear | wind â†‘, fog â†‘, particle.dust â†‘, light.tilt â†’ cold |
| Awe | light.tilt â†’ gold, divinity.aura â†‘, time.dilation â†‘ |
| Grief | fog â†‘, surface.wetness â†‘, audio.bed â†’ minor |
| Joy | wind â†‘ (gentle), particle.dust â†“, light.tilt â†’ warm |
| Combat tension | wind â†‘, particle.dust â†‘â†‘, time.dilation slight |

The mapping above is the **default profile**. Nativity lanes may override profile weights via signed cultural overlays.

---

## Â§2. Character performance-kit contract

A character is **not** a model file. A character is a signed bundle of seven artefacts.

### The seven artefacts of a `CharacterKit`

1. **Rig** â€” skinned biped/quadruped/etc. armature, hash-stable.
2. **Mesh** â€” base mesh, deterministically bound to rig.
3. **Blendshape set** â€” 52 ARKit-compatible facial blendshapes minimum.
4. **Voice DNA** â€” voice profile (timbre, pitch range, prosody preferences).
5. **Identity hash** â€” Blake2b-256 of (rig hash â€– mesh hash â€– blendshape hash â€– voice DNA hash).
6. **Acting verb permissions** â€” which acting verbs this character may execute (e.g., "blesses" requires divinity).
7. **Cultural overlay set** â€” per-nativity-lane gesture / idiom / posture overrides.

### Identity contract

The `IdentityHash` is invariant across **all 17 nativity lanes**. Krishna in Telugu T7 and Krishna in Hindi T7 share `IdentityHash`. Only the cultural overlay differs.

This is PCDU claim #11 (see [19_PCDU_AIM_LEDGER.md](./19_PCDU_AIM_LEDGER.md)).

---

## Â§3. Acting verb vocabulary

Cinema OS uses a closed vocabulary of acting verbs. The Performance Runtime composes verbs into a beat. Verbs are versioned; new verbs are added by amendment, not by inline invention.

### Initial verb set (v1)

| Verb | What it means | Required handles |
|---|---|---|
| `enter` | Cross into frame | rig + cam |
| `walk` | Locomotion with foot-IK + root-motion | rig + IK chain |
| `pause` | Hold pose with micro-tremor | rig |
| `gaze` | Eye focus + head turn | rig + eye constraints |
| `react` | Facial blendshape blend driven by ENS | blendshapes + drivers |
| `speak` | Phoneme-driven lipsync | blendshapes + voice |
| `gesture` | Cultural-overlay-specific arm/hand pose | rig + overlay |
| `breathe` | Periodic chest rise driven by ENS.arousal | rig + driver |
| `tremble` | Micro-tremor amplitude driven by ENS.fear | rig + driver |
| `blesses` | Divinity-only sacred gesture | rig + overlay + aura |
| `bows` | Cultural respect gesture | rig + overlay |
| `falls` | Loss of root-motion control | rig + physics |
| `weeps` | Tears + facial blend + breath disruption | blendshapes + driver |
| `exits` | Cross out of frame | rig + cam |

Every verb has a falsifying test (e.g. `walk` must produce ankle Z variance < Îµ under foot-IK â€” PCDU claim #4).

---

## Â§4. Performance-kit signing

```csharp
public sealed record CharacterKit(
    CharacterId Id,
    RigHash RigHash,
    MeshHash MeshHash,
    BlendshapeSetHash BlendshapeSetHash,
    VoiceDnaHash VoiceDnaHash,
    IReadOnlyList<ActingVerbId> PermittedVerbs,
    IReadOnlyDictionary<NativityLane, CulturalOverlayHash> Overlays,
    Blake2bHash IdentityHash,                          // bound across all nativities
    byte[] Signature                                   // RSA
);
```

The kit is produced by [AssetFactoryService](../src/AssetFactoryService/About.md) via Pae/V1 humanoid emission + Rigging via [RiggingService](../src/RiggingService/About.md). The voice DNA is registered via [VoiceService](../src/VoiceService/About.md). The identity hash is verified by [AssetIntelligenceService](../src/AssetIntelligenceService/About.md) before any render leg consumes the kit.

---

## Â§5. Cross-nativity continuity

When a character appears in multiple films across multiple nativity lanes:

1. The `IdentityHash` is identical across all instances.
2. The `RigHash`, `MeshHash`, `BlendshapeSetHash` are identical.
3. The `CulturalOverlayHash` differs per nativity.
4. The `VoiceDnaHash` may shift only within a registered "voice family" (e.g., Krishna's voice family is signed; a Telugu and a Hindi instance share family hash even if the per-recording hash differs).

Audit gate: spawning Krishna in 17 nativity cells produces 17 PerformancePlans whose `CharacterKit.IdentityHash` is byte-identical.

---

## Â§6. Why this design

Characters in generative AI tools are **prompts**. Worlds are **stock backgrounds**. Cinema OS treats both as **structured, signed, persistent runtime entities** whose identity is cryptographically verifiable across films, sessions, and cultural lanes. That is the difference between "a character that appeared in this video" and **"the same character who lived through this story."**

---

## Â§7. The 13 Lokas (worlds-as-souls)

> **Amended 2026-05-22** after a file-by-file audit of `src/CompletedAlready/ParentChildAllign/003_ANTARANGA_HANDOVER.md`. Twelve lokas are **places**. The thirteenth is **inside the character**. The thirteenth is a substrate primitive that makes 8 of the F0-F30 output formats actually executable; see also [`src/MyBrotherMemory/TASK_ANTARANGA_13TH_LOKA.md`](../src/MyBrotherMemory/TASK_ANTARANGA_13TH_LOKA.md).

### Â§7.1 The twelve outer lokas (places, rasa-typed)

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

Each loka ships as a **world soul-bundle** mirroring the character `CharacterKit`:

```
loka_<id>/
â”œâ”€â”€ hdri/{dawn,noon,dusk,night}.exr
â”œâ”€â”€ geometry/{ground,signature_props}.glb
â”œâ”€â”€ geometry/procedural_scatter.json
â”œâ”€â”€ shaders/rasa_modulators.json
â”œâ”€â”€ ambient_audio/{primary_rasa_layer,secondary_rasa_layer}.wav
â”œâ”€â”€ ambient_audio/crossfade_rules.json
â”œâ”€â”€ soul_manifest.json
â””â”€â”€ soul_bundle.sig                  // Blake2b-256 + RSA over canonical-JSON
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
    "krishna": 0.99, "radha": 0.99, "yashoda": 0.98, "ravana": 0.00
  },
  "max_concurrent_souls": 60,
  "supports_antaranga_descent": false
}
```

**Refusal as an engineering feature.** `soul_affinity[ravana] = 0.00` means the render farm **refuses** to render Ravana inside Vrindavan and writes the refusal to a signed audit ledger. This is the same No-Illusion contract enforced at narrative output (see [`03_OUTPUT_MATRIX.md`](./03_OUTPUT_MATRIX.md)) extended down to the spatial substrate.

### Â§7.2 The thirteenth â€” **Antaranga** (inner-world spatial primitive)

> *Antaranga* (Sanskrit: *inner space*) is a **virtual environment data structure bound by reference to a character soul**, whose geometry, lighting timeline, and populated entities are **procedurally derived from the character's signed `resonance_state`**.

It is **not** a 14th place. It is the **substrate** that makes the following F0-F30 formats executable.

```json
{
  "soul_class": "loka",
  "soul_id": "antaranga:<character_id>",
  "parent_soul_ref": "characters/<character_id>/soul_manifest.json",
  "rasa_dominance": "INHERITS_FROM_PARENT_RESONANCE_STATE",
  "geometry_generator": "procedural_from_parent_psyche",
  "camera_grammar_default": "impossible_pov",
  "scale_invariant": true,
  "physics_overrides": {
    "gravity_g":                  "0..2",
    "time_scale":                 "0.25..4",
    "object_persistence_seconds": "1..infinity"
  }
}
```

**Hard rules:**

1. Antaranga is **bound to a parent soul**. Free-standing Antaranga is a build-time analyzer failure.
2. Entering an Antaranga does not load a static HDRI. It **procedurally generates** geometry / lighting / inhabitants from the parent's `resonance_state.json`:
   - parent's recent `rasa_history` â†’ lighting timeline,
   - parent's `relationships` â†’ walking figures,
   - parent's unresolved verbs (blocked by rasa thresholds) â†’ **shadows** in the space.
3. A **second** character entering an Antaranga requires explicit `soul_affinity_special.antaranga_descent` permission on the parent soul. Krishna entering Arjuna's pre-Gita Antaranga is the canonical example.
4. Same `(parent_soul_id, resonance_state_hash, seed, kernel_version)` â†’ **byte-identical** Antaranga-generator output across machines. Antaranga lives behind determinism (Law 11), never in front.

### Â§7.3 Worked example â€” Arjuna's pre-Gita Antaranga

- **Lighting:** shifts between karuna mist-silver and bhayanaka indigo-night (drawn from Arjuna's recent `rasa_history`).
- **Walking figures:** Bhishma (gentle, distant, depth 0.85), Drona (closer, demanding, depth 0.90), young cousins (laughing, pre-war, marked `now_enemy=true`).
- **Shadows:** the bow refusing to be lifted (unresolved `pickup_bow` verb, blocked by `veera < 0.5`).
- **Time:** slowed to `0.25Ã—` (perceptual reality of doubt).

When Krishna enters under an `antaranga_descent` permission, the lighting rebalances toward `shanta`. **The Gita is the rebalancing process, frame by frame. The render is the philosophy.**

### Â§7.4 Which output formats Antaranga unlocks

| Format | What Antaranga unlocks |
|---|---|
| F8 Dream / Consciousness | this format with first-class soul binding |
| F13 Psychological Fracture | Antaranga with negative rasa_dominance + `time_scale > 1` |
| F18 Ritual Cinema | Antaranga overlay during chant â€” devotee sees deity inside devotee |
| F21 Memory Cinema | Antaranga driven by `rasa_history` past entries |
| F22 Mythic Symbol Cinema | shadows-as-unresolved-verbs IS symbolic embodiment |
| F28 Non-Human Perspective | Antaranga bound to a non-human soul |
| F29 Reality-Bending Physics | `physics_overrides` is exactly the substrate this format needs |
| F30 Living Myth Engine | Cinematic Discovery loop explores Antaranga space â†’ new myths emerge |

### Â§7.5 Falsifying gates (informative â€” full version in the task)

- **Spatialization-readability:** 60 mythology-literate viewers describe the character's emotional state from the Antaranga render vs a generic-dream baseline. Hypothesis: Antaranga descriptions match `resonance_state` rasa history significantly better than baseline (Ï‡Â² p < 0.01).
- **Soul-grounding:** Antaranga with full `resonance_state` history beats Antaranga with empty history at â‰¥ 70 % viewer preference.
- **Refusal-ledger:** attempt to render Ravana inside Vrindavan â†’ refusal record signed; tampering breaks verify.
- **Antaranga-binding:** instantiate a free-standing Antaranga without `parent_soul_ref` â†’ build failure (analyzer).
- **Determinism:** same inputs in â†’ byte-identical generator output on machines A and B.

### Â§7.6 One-line takeaway

> Twelve worlds are places. The thirteenth is inside the character. **Render the resonance, not just the environment.**
