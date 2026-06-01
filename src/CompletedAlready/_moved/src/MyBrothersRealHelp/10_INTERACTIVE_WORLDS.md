# 10 — Interactive Worlds (Environments That React to Emotion)

> Your phrase: *"worlds can be interactacted."* This is the formal mechanism.

---

## The principle

The environment is not a backdrop. It is **a participant in the emotional state of the scene.** When the hero's `fear` rises, the wind drops. When `awe` peaks, the light tilts gold. When `grief` dominates, fog thickens at ankle height. This is what Kurosawa, Tarkovsky, and Mani Ratnam do implicitly. SIL does it **explicitly, deterministically, signed.**

---

## The world-reaction grammar

Every environment asset (delivered by OWN3DAssetCreatorAI) exposes a small, frozen set of **reaction handles**:

```jsonc
{
  "asset_id": "env_valley_v1",
  "asset_version": "1.0.0",
  "reaction_handles": {
    "wind_speed":         { "range_m_s": [0.0, 6.0], "default": 1.2 },
    "fog_density_low":    { "range":     [0.0, 1.0], "default": 0.3 },
    "fog_height_m":       { "range_m":   [0.2, 4.0], "default": 1.0 },
    "leaf_dapple_amp":    { "range":     [0.0, 1.0], "default": 0.4 },
    "ambient_kelvin":     { "range_k":   [3500, 7500], "default": 5500 },
    "ambient_intensity":  { "range":     [0.2, 2.0], "default": 1.0 },
    "particle_drift_speed": { "range":   [0.0, 1.0], "default": 0.2 },
    "water_surface_calm": { "range":     [0.0, 1.0], "default": 0.7 },
    "rumble_low_freq":    { "range":     [0.0, 1.0], "default": 0.0 }
  }
}
```

These handles are **Geometry Nodes inputs** in Blender (or shader inputs / particle inputs / audio gain inputs). They are deterministic — same value → same render.

---

## The mapping (emotion → world)

SIL's `WorldReactionKernel` maps `EmotionalTopology.trajectory(t)` to reaction handle values per frame:

```
wind_speed(t)         = clip(default - 0.8·fear(t),     min, max)     # fear stills the wind
fog_density_low(t)    = clip(default + 0.5·grief(t) + 0.3·anticipation(t), min, max)
fog_height_m(t)       = clip(default + 1.2·grief(t),    min, max)     # grief sinks
leaf_dapple_amp(t)    = clip(default + 0.6·awe(t),      min, max)
ambient_kelvin(t)     = default - 2000·fear(t) + 1500·awe(t)          # cool with fear, gold with awe
ambient_intensity(t)  = clip(default + 0.4·resolve(t) - 0.3·fear(t), 0.2, 2.0)
particle_drift_speed(t) = clip(default + 0.8·anticipation(t), min, max)
water_surface_calm(t) = clip(default - 0.7·fear(t),    min, max)
rumble_low_freq(t)    = clip(0.7·fear(t) + 0.5·anticipation(t), 0, 1)
```

Coefficients are nativity-modulated (file 09 vocabulary). E.g., T2 devotional scales `ambient_kelvin` shift toward warm 2.5× harder.

---

## Per-frame WorldReactionTrack PCDU node

```jsonc
{
  "type": "WorldReactionTrack",
  "scene_id": "S07_valley_descent",
  "asset_id": "env_valley_v1",
  "fps": 24,
  "frames": 144,
  "tracks": {
    "wind_speed":         [1.2, 1.18, 1.10, 0.92, 0.71, ...],
    "fog_density_low":    [0.30, 0.33, 0.41, 0.48, 0.52, ...],
    "ambient_kelvin":     [5500, 5350, 4980, 4500, 4180, ...],
    "rumble_low_freq":    [0.00, 0.08, 0.18, 0.31, 0.42, ...],
    ...
  },
  "reason_trace": [
    "VL.cog.sil.world: wind_speed drops 1.2→0.71 as fear rises 0.18→0.62 (rope_grip beat)",
    "VL.cog.sil.world: ambient_kelvin shifts 5500→4180 (cool_cast on fear peak)",
    ...
  ],
  "sig_blake2b256": "..."
}
```

This rides alongside `DirectionPlan` in the same PCDU bundle. Interpreters (Blender F-renderer; preview F1/F4) read this track and drive their Geometry Nodes / shader inputs.

---

## The world–character handshake

When the character interacts with the world, both must agree:

**Example — rope grip:**
- Character: `krishna.left_hand.trembleAmp = 0.7`, `pose.grip_phase = 1.0`.
- World: `rope_creak_audio.gain = 0.8`, `dust_puff_at_handhold = emit(intensity=0.4)`.

The handshake is expressed as a **bilateral event** in DirectionPlan:

```jsonc
"world_char_handshakes": [
  {
    "at_ms": 3600,
    "beat": "rope_grip",
    "character_actions": [
      { "char": "krishna", "limb": "left_hand", "verb": "grip", "intensity": 0.85 },
      { "char": "krishna", "face": "held_breath", "duration_ms": 240 }
    ],
    "world_reactions": [
      { "audio": "rope_creak", "gain_lead_ms": -120, "peak_db": -8 },
      { "particle": "dust_puff_at_handhold", "intensity": 0.4 }
    ],
    "phase_lock_window_ms": 80,
    "reason": "body_world_phase_lock at grip beat"
  }
]
```

This is the formal expression of "characters can act and do anything" *and* "worlds can be interacted with" — together.

---

## What this enables that critics said was impossible

Critic: *"environment reacted emotionally."* Done — `WorldReactionTrack` is computed from ET.

Critic: *"interactive worlds."* Done — bilateral handshake at every beat-verb.

Critic: *"physical simulation needed for cloth/water/dust/fire."* For v0 we use **parametric Geometry Nodes** (analytical drift, fog density, particle counts) — not full PIC/FLIP. We make this honest: NOT PIC. We label it "parametric reactive environment." That is enough for cinema (Tarkovsky's water was practical, not simulated; the *effect* is what matters).

Future phase (locked as Cinema OS E5.12+): swap parametric for true simulation cache. Not before.

---

## Falsifiable test gate

1. **Determinism** — same scene → byte-identical `WorldReactionTrack`.
2. **Boundedness** — every track value within asset-declared `range`.
3. **Phase coupling** — at every world-char handshake, audio peak within ±2 frames of visual event in 95%+ cases.
4. **Engagement uplift** — world-reaction-on vs off, A/B → composite uplift ≥ 0.06.
5. **Nativity mapping** — T2 devotional renders shift `ambient_kelvin` 2.5× harder than T7 baseline; assert numerically.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.World`.
- New kernel: `public static class WorldReactionKernel`.
- Reason-trace: `Ns = "VL.cog.sil.world"`.
- Reads ET trajectory + beat sequence + asset reaction-handle manifest.
- Writes `WorldReactionTrack` PCDU node.
- Interpreters (Blender F-renderer; preview F1/F4) gain `ApplyWorldReactionTrack(...)`.

---

## What OWN3DAssetCreatorAI must deliver (forward-link)

Every environment asset OWN3D produces must:

1. Expose the 9 reaction handles above (subset acceptable if labelled).
2. Provide Geometry Nodes / shader graph wiring those handles.
3. Stamp a deterministic `asset_id` and `asset_version`.
4. Provide a signed manifest enumerating handle ranges and defaults.

See file 16 for the formal handshake spec.

Continue to file 11.
