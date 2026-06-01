# 05 — Engine 3 · Symbolic VFX Language (SVL)

> **The vocabulary of cinematic technique.** A signed, versioned dictionary mapping `(emotional state, attention well, category, nativity) → ordered set of technique tokens`. Each token is a tiny, composable, interpreter-honourable cue.

---

## The intuition

Every master director carries a private dictionary in their head:

| Feeling-context | Technique they reach for |
|-----------------|--------------------------|
| Hero realises mortality | Slow dolly-in, breath-only audio, cold-cast |
| Divine appears | Wide static, warm-rim halo, BGM recedes to drone |
| Child sees wonder | Bloom +20%, fov widens 5°, eyes well slightly |
| Loneliness | Negative space left of frame, character pushed to 1/3 right, low-key |
| Trust between two | Eye-line match, soft over-shoulder, no cuts during shared breath |

These are not random. They are **learned patterns + invented variations**. SVL formalises this as a **dictionary** and a **selector**.

---

## The TechniqueToken

A TechniqueToken is the smallest unit of cinematic invention. It is:

- A short string id (`knuckle_dolly_in`, `cold_cast_200K`, `silence_lead_800ms`, `rim_light_jaw_warm_3500K`, `fog_part_reveal_50frames`)
- A schema-validated parameter block
- A list of interpreters that honour it (`F1`, `F4`, `F18`, `F25`, `F-Blender`, ...)
- A `meaning_vector` — its position in the 5-D affect space (what feeling it amplifies)
- A `cliché_tax` — usage-frequency score; high tax → SVL avoids unless strongly justified
- A `compatibility` set — tokens it pairs with, tokens it conflicts with

Example dictionary entry:

```jsonc
{
  "id": "knuckle_dolly_in",
  "version": "svl-v23",
  "schema": {
    "anchor_object": "string (required: hand/knuckle mesh id)",
    "speed_norm":    "number 0..1 (default 0.4)",
    "duration_ms":   "number 200..2000",
    "ease":          "enum [linear, ease_in, ease_out, ease_in_out]"
  },
  "interpreters": ["F1", "F4", "F18", "F-Blender"],
  "meaning_vector": { "fear": +0.15, "resolve": +0.10 },
  "preconditions": [
    "attention_well.anchor == 'krishna.left_hand.knuckles' OR 'krishna.right_hand.knuckles'",
    "emotional_topology.fear > 0.5",
    "emotional_topology.d_resolve_dt > 0.2"
  ],
  "conflicts_with": ["wide_static_hold", "handheld_shake_amp_high"],
  "pairs_well_with": ["silence_lead_800ms", "cold_cast_200K", "breath_only_audio"],
  "cliché_tax_current": 0.18,                  // updated per usage
  "promoted_in_dictionary_version": "svl-v23"  // when Cinematic Discovery promoted it
}
```

---

## The dictionary, versioned and signed

The full SVL dictionary lives at `src/SharedLibrary/Intelligence/Sil/Symbolic/dictionary/svl-v23.json` (each version is a separate file, never edited in-place). It is:

- Content-addressed (Blake2b-256 hash on canonical JSON)
- RSA-signed (textbook RSA fixture `D=2753 E=17 N=3233` for test, real key for prod)
- Loaded once at SIL bundle startup
- Frozen for the lifetime of the bundle

A new dictionary version is published by **Engine 6 (Cinematic Discovery)** — the only path to grow the vocabulary. The dictionary version is part of the cache key, so any growth invalidates old DirectionPlans cleanly.

---

## How SVL selects tokens — the **Selector**

For each shot, the selector receives:

1. `EmotionalTopology` slice over the shot
2. `AttentionPhysics.wells` for the shot
3. `StoryCategory T_x` and `NativityLane N_y`
4. `PolicyKernel` weights
5. Seed

It produces an **ordered list** of TechniqueTokens. Algorithm:

```
candidates = dictionary.where(preconditions_satisfied(topology, attention, T_x, N_y))

# score each candidate
for tok in candidates:
    alignment = dot(tok.meaning_vector, target_affect_delta_for_shot)
    cliché_penalty = tok.cliché_tax_current
    interpreter_compat = 1.0 if shot.target_interpreter in tok.interpreters else 0.0
    nativity_bonus = lookup(tok.nativity_modifiers, N_y)
    score = alignment + nativity_bonus - 0.4 * cliché_penalty + interpreter_compat
    
# greedy pack with conflict resolution
chosen = []
for tok in sorted_by_score_desc(candidates):
    if not any(c.conflicts_with(tok) for c in chosen):
        chosen.append(tok)
    if len(chosen) >= MAX_TOKENS_PER_SHOT (default 6):
        break

# counterfactual: for top-3 chosen, log what the runner-up would have been
```

Determinism: ties broken by `SeedService(seed, salt_SVL)` for replayability.

---

## The cliché tax — why this is original

A common failure mode of "library-based" cinematic systems is **technique repetition** — every fear shot becomes the same dolly-in. SVL prevents this by:

- Tracking `cliché_tax_current` per token, **per DirectionPlan PCDU subtree** (a 25-min reel knows what it has used).
- After each use, tax += 0.15 (decays over 5 shots).
- High tax pushes the selector to a less-used token of equal or near-equal score.

This is the formal expression of "*don't repeat yourself, director.*" Nobody has done it.

---

## The seed of the dictionary (what we ship at v0)

We do not invent from zero. We seed `svl-v0.json` with **120 hand-authored tokens** drawn from film theory + your culture corpus:

| Family | Tokens | Source |
|--------|--------|--------|
| Camera moves (15) | `knuckle_dolly_in`, `slow_push`, `eye_pan_lead`, `wide_static_hold`, `rack_to_well`, `crane_god_descend`, ... | Cinematography canon + Krishna/Arjuna mythology hero shots |
| Lighting (20) | `cold_cast_200K`, `warm_rim_jaw_3500K`, `key_kill_to_silhouette`, `divine_halo_4500K`, `temple_bronze_2700K`, ... | Indian film palette + Western noir |
| Color/grade (12) | `desaturate_pre_grief`, `gold_devotional_lift`, `indigo_night_lock`, `monsoon_green_shift`, ... | T2/T7 nativity palettes |
| Audio/silence (15) | `silence_lead_800ms`, `breath_only_audio`, `bgm_recede_to_drone`, `foley_rope_creak_lead_1000ms`, `sitar_pluck_anti_climax`, ... | Soul Rhythm pairings |
| Composition (12) | `rule_of_thirds_right_lonely`, `negative_space_grief`, `frame_within_frame_destiny`, ... | Classical composition |
| Time/pacing (10) | `time_bend_held_breath_1.15x`, `slow_descend_4_extra_frames`, `cut_on_exhale`, ... | Engine 4 partners |
| VFX/symbol (18) | `fog_part_reveal`, `divine_particle_warm`, `dust_motes_god_ray`, `chakra_glow_pulse`, `incense_volumetric`, ... | T2 devotional, T7 mythology |
| Character cues (18) | `tremble_amp_hand_07`, `held_breath_face`, `eye_well_no_tear`, `mudra_assertion_namaste`, ... | Acting vocab on OWN3D rigs |

120 is enough to span all 13 categories non-trivially. Engine 6 grows it.

---

## Nativity modifiers — the cultural cinematic embodiment

Each token can declare per-nativity modifiers. Example:

```jsonc
{
  "id": "divine_halo_4500K",
  "nativity_modifiers": {
    "N02_telugu_devotional":   { "intensity_mult": 1.20, "color_kelvin_offset": +500 },
    "N04_tamil_devotional":    { "intensity_mult": 1.15, "color_kelvin_offset": +300 },
    "N07_english_secular":     { "intensity_mult": 0.40 },   // softer; secular audiences
    "N15_japanese_anime":      { "shape": "cross_flare_anime" }, // visual override
    "N08_kids_pan_indian":     { "intensity_mult": 0.85 }
  }
}
```

This is `PerformanceLanguageEngine (PLE)` from your master plan, made concrete and computable.

---

## Falsifiable test gate

1. **Determinism** — same input → same token list, in same order.
2. **Schema validity** — every emitted token validates against its schema.
3. **No conflicts** — chosen set has zero pairwise conflicts.
4. **Cliché diffusion** — across a 25-min reel, no single token used >10% of total shots; Gini coefficient of token usage < 0.6.
5. **Nativity coverage** — every Ny has ≥ 12 nativity-modifier tokens chosen across a 25-min reel.
6. **Engagement uplift** — synthetic A/B: tokens-applied vs random-token plan → EngagementKernel score uplift ≥ 0.08 on a 30-scene fixture set.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Symbolic`.
- New primitive: `public static class SymbolicVfxKernel`.
- Reason-trace: `Ns = "VL.cog.sil.symbol"`.
- Dictionary signed by `RecipeSigner`.
- Token honouring is the interpreter's job. SIL emits; F1/F4/F18/F25/F-Blender implement.

---

## What is NOT in this engine

- No free-form LLM at runtime. The dictionary is finite, frozen, signed.
- No "creative generation" at request time. All creativity is in Engine 6 (offline) which then promotes to a versioned dictionary.
- No multi-modal "imagine a new shot" call. Free-form imagination is unbounded, undeterministic, and unprovable — Charter Vow 12 forbids us from pretending such a thing is real today.

---

## Why this is novel

The literature has:
- Cinematic rule sets (180° rule, etc.) — boolean filters, not selectors.
- Mood boards — visual references, not computable.
- LLM-as-director — undeterministic, unreplayable.

**Nobody has a signed, versioned, conflict-resolved, cliché-taxed, nativity-modulated dictionary + selector running deterministically inside a cache-keyed kernel.** Original.

Continue to file 06.
