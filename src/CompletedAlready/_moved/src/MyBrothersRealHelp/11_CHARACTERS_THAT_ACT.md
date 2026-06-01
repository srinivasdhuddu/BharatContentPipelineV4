# 11 — Characters That Act (And Do Anything)

> Your phrase: *"characters can act and do anything."* This is the formal acting vocabulary on owned rigs.

---

## The principle

A character is **not the mesh**. A character is a **typed performance contract** that the mesh must honour. SIL commands the performance contract. OWN3DAssetCreatorAI delivers a mesh that exposes the contract's handles.

---

## The performance-kit a character rig MUST expose

Every character asset OWN3D ships must implement this contract:

```jsonc
{
  "rig_id": "krishna_hero_v1",
  "rig_version": "1.0.0",

  "skeleton": "mixamo_humanoid_v1",          // standardised — Mixamo retarget guaranteed
  "skeleton_extras": ["finger_joints_full", "spine_4_segment", "eye_aim_pair"],

  "blendshapes_facial": {                    // 52-channel ARKit-compatible
    "schema": "arkit_52_v1",
    "channels": [ "browInnerUp", "browDownLeft", "browDownRight",
                  "eyeBlinkLeft", "eyeBlinkRight", "eyeWideLeft", "eyeWideRight",
                  "jawOpen", "mouthSmileLeft", "mouthSmileRight",
                  ... 52 in total ]
  },

  "blendshapes_visemes": {                   // 12 lipsync visemes — Telugu + English
    "schema": "viseme_12_v1",
    "channels": [ "vis_AA", "vis_AE", "vis_AH", "vis_EE", "vis_IH", "vis_OH",
                  "vis_OO", "vis_MM", "vis_FF", "vis_TH", "vis_SS", "vis_REST" ]
  },

  "blendshapes_emotion_mixer": {             // 8 macro emotion sliders
    "schema": "emotion_8_v1",
    "channels": [ "emo_fear", "emo_resolve", "emo_awe", "emo_grief",
                  "emo_anticipation", "emo_joy", "emo_anger", "emo_neutral" ]
  },

  "blendshapes_micro": {                     // small physical shape keys SIL needs
    "channels": [ "trembleAmp_left_hand", "trembleAmp_right_hand",
                  "held_breath", "swallow", "lip_quiver",
                  "shoulder_drop", "knuckle_whiten" ]
  },

  "metadata": {
    "performance_class": "hero",             // hero | supporting | crowd
    "voiceprint_id": "krishna_male_baritone_v1",
    "default_pose": "standing_neutral"
  },

  "manifest_sig_blake2b256": "..."
}
```

Any rig that does not satisfy this manifest is rejected at SIL-ingest time. Determinism + interoperability.

---

## The acting-verb vocabulary

SIL commands characters via a **finite verb language**. Each verb compiles into rig channel commands:

| Verb | Inputs | Compiles to |
|------|--------|-------------|
| `look_at(target, ms_lead)` | target mesh, lead time | eye_aim + slight head turn after delay |
| `grip(object, intensity)` | object mesh, 0..1 | hand IK + finger curl + knuckle_whiten + trembleAmp |
| `walk(path, speed, gait)` | spline path, m/s, gait | Mixamo walk cycle retarget + path constraint |
| `kneel(direction)` | direction | Mixamo kneel + spine bend |
| `embrace(target, depth)` | target rig, 0..1 | dual-rig IK constraint + emotion_mixer.joy ramp |
| `draw(weapon, hand)` | weapon mesh, hand | Mixamo draw clip + grip on weapon |
| `release(weapon)` | weapon | unhook constraint + emotion_mixer.resolve peak |
| `exhale(duration, depth)` | ms, 0..1 | held_breath ramp + visemes_rest + audio breath waveform |
| `say(phoneme_sequence)` | viseme timeline | viseme channels keyframed + audio TTS lock |
| `tremble(limb, amp, ms)` | limb, 0..1, duration | trembleAmp channel + procedural noise |
| `gesture(name)` | named library | Mixamo gesture clip (namaste, mudra_assertion, point, etc.) |
| `fall(target_pose, ms)` | target, duration | ragdoll-blended Mixamo fall |
| `react(beat_id, intensity)` | upstream beat, 0..1 | emotion_mixer drive + face channels |

**This list is bounded.** "Do anything" means **compose verbs in unbounded sequences**, not invent new low-level verbs at runtime. New verbs are added by version-bumped vocabulary (analogous to SVL dictionary bump in Engine 6).

---

## SIL → character compile output

For each shot, DI emits a per-character `PerformanceTrack`:

```jsonc
{
  "type": "PerformanceTrack",
  "scene_id": "S07_valley_descent",
  "rig_id": "krishna_hero_v1",
  "fps": 24,
  "frames": 144,

  "verb_timeline": [
    { "at_ms":    0, "verb": "walk",     "args": { "path":"P_S07_01", "speed": 0.9, "gait":"cautious" } },
    { "at_ms": 2400, "verb": "look_at",  "args": { "target":"rope_anchor", "ms_lead": -200 } },
    { "at_ms": 3000, "verb": "grip",     "args": { "object":"rope.knot_top", "intensity": 0.85 } },
    { "at_ms": 3600, "verb": "exhale",   "args": { "duration": 240, "depth": 0.9 } },
    { "at_ms": 3600, "verb": "tremble",  "args": { "limb":"left_hand", "amp": 0.7, "ms": 1200 } },
    { "at_ms": 4800, "verb": "react",    "args": { "beat_id":"first_step", "intensity": 0.6 } }
  ],

  "facial_keyframes": [
    { "at_ms": 3600, "channel": "held_breath", "value": 1.0 },
    { "at_ms": 3840, "channel": "held_breath", "value": 0.0 },
    { "at_ms": 3000, "channel": "emo_fear",    "value": 0.62 },
    ...
  ],

  "emotion_mixer_envelope": [                  // sampled from ET trajectory
    { "at_ms":    0, "fear": 0.05, "resolve": 0.40, "awe": 0.10, "grief": 0.0,  "anticipation": 0.50, "joy": 0.0, "anger": 0.0, "neutral": 0.3 },
    { "at_ms":  500, "fear": 0.09, ... },
    ...
  ],

  "audio_timeline": [
    { "at_ms": 3600, "kind": "breath_exhale_held", "voiceprint": "krishna_male_baritone_v1", "duration_ms": 240, "peak_db": -10 }
  ],

  "reason_trace": [
    "VL.cog.sil.character: grip at 3000 (beat=rope_grip, intensity 0.85 from AP well intensity 0.85)",
    "VL.cog.sil.character: exhale_held lock-synced to grip (SR breath_lock)",
    "VL.cog.sil.character: tremble.left_hand.amp=0.7 (ET.fear=0.62 × hand_amp_coeff)"
  ],

  "sig_blake2b256": "..."
}
```

This rides alongside `DirectionPlan` and `WorldReactionTrack` in the same PCDU bundle.

---

## How "anything" is actually expressed

A scene of *Krishna lifting the Govardhana mountain*:

```
verb_timeline = [
  { walk(path_to_mountain_base, speed=0.6, gait="determined") },
  { kneel("toward_mountain") },
  { gesture("mudra_assertion") },
  { grip("mountain.base", intensity=1.0) },
  { exhale(duration=400, depth=1.0) },
  { gesture("lift_one_finger") },         // the iconic single-finger lift
  { tremble("right_arm", amp=0.2, ms=2000) },  // controlled effort, not weakness
  { say(phoneme_sequence_for("कृष्ण उवाच ...")) },
  { ... }
]
```

That is "anything." Sequenced finite verbs. Owned rig. Deterministic. Replayable.

---

## Falsifiable test gate

1. **Manifest gate** — rig without required channels rejected at ingest.
2. **Verb compile gate** — every verb produces valid rig channel data; no nulls.
3. **Determinism** — same `PerformanceTrack` from same inputs.
4. **Audio-visual phase lock** — visemes within ±1 frame of audio TTS; breath-lock within ±2 frames.
5. **Emotion envelope continuity** — no `|d(channel)/dt| > 6.0 / second` (no jolts).
6. **Mixamo retarget integrity** — verbs use canonical Mixamo bones; retarget passes round-trip test.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Character`.
- New kernel: `public static class PerformanceCompileKernel`.
- Reason-trace: `Ns = "VL.cog.sil.character"`.
- Reads DirectionPlan + ET trajectory + beat sequence + rig manifest.
- Writes `PerformanceTrack` PCDU node per character.
- Interpreters (Blender F-renderer; preview F1/F4 for placeholder) gain `ApplyPerformanceTrack(...)`.

---

## What OWN3DAssetCreatorAI must deliver (forward-link)

The character performance-kit manifest is OWN3D's contract. OWN3D guarantees:

1. Mesh + skeleton + Mixamo retarget OK.
2. 52 ARKit + 12 visemes + 8 emotions + 7 micro shape keys baked.
3. Signed manifest with deterministic hash.
4. Per-rig voiceprint asset (TTS voice ID).
5. Default pose + idle clip.

See file 16 for the full handshake spec.

Continue to file 12.
