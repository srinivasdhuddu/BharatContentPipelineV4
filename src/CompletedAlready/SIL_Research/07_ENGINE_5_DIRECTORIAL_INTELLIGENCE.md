# 07 — Engine 5 · Directorial Intelligence (DI)

> **The conductor.** Fuses outputs of Engines 1–4 into one signed, replayable, conflict-free `DirectionPlan` PCDU node. Enforces cinematographic rules. Emits reason-trace + counterfactual on every shot.

---

## What DI does in one paragraph

DI is the *only* engine that produces output the renderer cares about. Engines 1, 2, 3, 4 produce **intermediate physics** (trajectories, fields, tokens, rhythms). DI **fuses** them into a per-shot, per-frame **DirectionPlan** that an interpreter can obey without any further interpretation. DI also resolves conflicts (e.g. SVL wants `wide_static_hold` but AP says `knuckles` is the well — DI says no, picks differently or overrules SVL), enforces hard cinematographic rules (180° line, eye-line match, screen-direction continuity), and writes the reason-trace plus counterfactual for every decision.

---

## The DI pipeline (deterministic, signed, cacheable)

```
INPUT
  ├─ scene PCDU (beats, characters, environment, T_x, N_y)
  ├─ PolicyKernel.AxisWeights
  ├─ EmotionalTopology.trajectory          (Engine 1)
  ├─ AttentionPhysics.fields_and_wells     (Engine 2)
  ├─ SymbolicVfx.token_candidates          (Engine 3) — UNORDERED
  ├─ SoulRhythm.windows_bends_locks        (Engine 4)
  ├─ seed
  └─ kernel_version, dictionary_version

STEP 1 — Shot boundary derivation
  Use cut_affordances (SR) + well-handoff points (AP) + beat boundaries
  to compute shot boundaries. Hard rule: every beat-verb is fully inside
  exactly one shot (no beat crosses a cut).

STEP 2 — Per-shot shot-design
  For each shot, decide:
    - shot_size       (XCU / CU / MS / WS / XWS)
    - shot_angle      (eye-level / low / high / dutch / overhead)
    - camera_move     (static / dolly_in / dolly_out / pan / track / rack)
    - lens_mm         (24 / 35 / 50 / 85 / 135)
    - subject_anchor  (which mesh defines framing)
  
  Selection: rule-table seeded by (T_x, AP.well, ET.dominant_axis).
  Conflict with SVL token? Resolve: shot-design wins; SVL drops token.

STEP 3 — Token enforcement
  For chosen SVL tokens, attach to shot. Check preconditions vs shot
  design. Drop incompatible tokens. Log dropped tokens as
  counterfactual.

STEP 4 — Rhythm enforcement
  Apply SR.silence_windows + tempo_bends + breath_locks to per-frame
  data of the shot.

STEP 5 — Continuity rules
  - 180° line: subject_screen_direction must be consistent across cuts.
  - Eye-line: cut from char A looking-right → char B framed left.
  - Match-on-action: if SR.cut_affordance is mid-motion, snap action
    phase across cut.
  - Screen-direction: travel must continue same direction unless
    deliberately broken (rule_break_intent flag).

STEP 6 — Engagement validation
  Synthetic re-score: feed the shot's resulting beat-plus-techniques
  back into EngagementKernel.Score. Reject the plan if predicted
  score < AxisWeights.threshold. Iterate by relaxing lowest-score
  axis (up to 3 retries with different seeds).

STEP 7 — Reason-trace emission
  For each decision, emit "VL.cog.sil.<sub-namespace>: <one-liner>".
  For each decision with a non-trivial alternative, emit a
  counterfactual: "alt {tok_id, score_delta}".

STEP 8 — Sign + cache
  canonical_json(plan) → blake2b256 → RSA-sign with kernel key.
  PcduStore.Put(cache_key, signed_plan).

OUTPUT
  ──► DirectionPlan PCDU node
```

---

## The per-shot record DI emits

```jsonc
{
  "shot_id": "S07_03",
  "start_ms": 3000,
  "end_ms": 4800,
  "duration_ms": 1800,

  "shot_design": {
    "size":  "CU",
    "angle": "eye_level_slight_low",
    "move":  "dolly_in",
    "lens_mm": 85,
    "subject_anchor": "krishna.left_hand.knuckles"
  },

  "subject_screen_direction": "right",          // for 180° rule
  "screen_position_norm": { "x": 0.43, "y": 0.58 },

  "applied_tokens": [
    "knuckle_dolly_in@svl-v23",
    "cold_cast_200K@svl-v23",
    "rim_light_jaw_warm_3500K@svl-v23"
  ],

  "rhythm_overlays": {
    "silence_window": { "start_ms": 3000, "end_ms": 3800, "mix": "breath_only" },
    "tempo_bend": null,
    "breath_lock": { "at_ms": 3600, "char": "krishna", "audio_event": "exhale_held" }
  },

  "performance_cues": {
    "krishna.face.held_breath": true,
    "krishna.left_hand.trembleAmp": 0.7,
    "krishna.eyes.lookat": "rope_knot_below"
  },

  "engagement_prediction": {
    "anticipation": 0.81,
    "rewardDensity": 0.42,
    "curiosityGradient": 0.55,
    "motionSatisfaction": 0.71,
    "cognitiveLoad": 0.32,
    "rhythmLock": 0.88,
    "composite": 0.84
  },

  "reason_trace": [
    "VL.cog.sil.topology: fear=0.62, resolve=0.55, d_resolve_dt=+0.42 → climb-into-resolve shot",
    "VL.cog.sil.attention: well=knuckles, rival=face Δ0.15, lead-look-from t=2400ms",
    "VL.cog.sil.symbol: knuckle_dolly_in chosen (score 0.91, cliché_tax 0.18)",
    "VL.cog.sil.symbol: cold_cast_200K chosen (score 0.83, alignment with fear+0.15)",
    "VL.cog.sil.rhythm: silence_window 3000-3800 (pre_grip_tension)",
    "VL.cog.sil.rhythm: breath_lock at 3600 (rope_grip)",
    "VL.cog.sil.di.continuity: subject_screen_direction=right (matches S07_02)",
    "VL.cog.sil.di.validate: composite engagement 0.84 > threshold 0.78"
  ],

  "counterfactual_summary": {
    "shot_design_alt": { "move": "static_hold", "score_delta": -0.07 },
    "token_alt": { "instead_of": "knuckle_dolly_in", "alt": "wide_static_hold", "score_delta": -0.12 },
    "rhythm_alt": { "without_silence_window": -0.16 }
  }
}
```

This is everything the interpreter needs. **The interpreter does not interpret SIL — it obeys SIL.**

---

## The conflict-resolution algebra

Conflicts are inevitable. DI resolves them by a strict priority lattice:

```
Priority 1 (NEVER violate):
  - 180° line rule
  - Eye-line match
  - Beat-verb boundary integrity (verb cannot cross cut)
  - PolicyKernel hard constraints (e.g. T8 kids: no cold_cast_200K below ratings threshold)
  - Determinism: never read clock/IO

Priority 2 (Strong preference; violate only if Priority 1 forces):
  - SoulRhythm.silence_windows  (the soul of the scene)
  - AttentionPhysics primary well
  - EmotionalTopology peak alignment with shot midpoint

Priority 3 (Optimisable):
  - SymbolicVfx token selection
  - Shot-design specifics
  - Cliché diversification

Resolution: if Priority N tokens conflict, drop the lower-scored one,
log counterfactual. If Priority 1 violates, retry with new seed
(up to 3 times) before failing the scene with a structured error.
```

---

## What DI does NOT decide

- **Story.** That came from upstream. SIL is mute on plot.
- **Asset choice.** OWN3DAssetCreatorAI supplies the assets. SIL anchors to mesh ids.
- **Render quality.** Renderer decides resolution/AA/shading. SIL only commands cinematography.
- **Final music.** BGM remains rule-based; SR only commands silence/mix-level.
- **Language/dubbing.** Translation/TTS happen at the audio layer; SIL only commands timing locks.

DI is narrow. Narrow = provable.

---

## Falsifiable test gate

1. **Determinism** — same inputs → byte-identical `DirectionPlan` (after canonical-json).
2. **180° rule audit** — across 100 fixture scenes, zero violations.
3. **Eye-line audit** — across 100 fixture scenes, zero violations.
4. **Engagement gate** — every emitted plan has `composite ≥ 0.78`.
5. **Counterfactual presence** — every shot record has non-empty `counterfactual_summary` (no "void director" shots).
6. **Replay** — Plan v23 produced 30 days ago must replay byte-identically today on the same machine (PcduStore hit rate test).
7. **Signature roundtrip** — `RecipeSigner.Verify(plan, sig) == true` for 100% of emitted plans.
8. **Conflict resolution** — synthetic adversarial input (mutually incompatible tokens) produces a valid plan via documented drops; no exception.

---

## Connection to existing code

- New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil.Director`.
- New primitive: `public sealed record DirectionPlan(...)` (sealed record, primary-constructor only, per Rule 6).
- New kernel: `public static class DirectorialIntelligenceKernel`.
- Reason-trace: `Ns = "VL.cog.sil.di"` and sub-namespaces.
- Signed by `RecipeSigner`. Cached via `PcduStore`.
- Reads `PolicyKernel`, `EngagementKernel` from shipped code (read-only).
- Interpreters (`F1`, `F4`, `F18`, `F25`, future `F-Blender`) gain `ApplyDirectionPlan(plan)` method — purely additive, no edits to existing methods.

---

## Worked end-to-end — valley/rope scene S07 produces this plan

```jsonc
{
  "type": "DirectionPlan",
  "version": "v0",
  "scene_id": "S07_valley_descent",
  "scene_hash": "blake2b256:c8f1...e203",
  "kernel_version": "sil-2026-05.E5-5.v0",
  "dictionary_version": "svl-v23",
  "seed": 14771,
  "produced_at_utc": "2026-05-04T12:00:00Z",

  "shots": [
    { /* S07_01: wide of valley + krishna entering (0.0-1.4s) */
      "shot_design": { "size": "WS", "move": "static_hold", "lens_mm": 35,
                       "subject_anchor": "krishna.root" },
      "applied_tokens": ["wide_establish_intimidate@svl-v23", "fog_drift_low@svl-v23"],
      ...
    },
    { /* S07_02: MS push toward rope as krishna sees it (1.4-3.0s) */
      "shot_design": { "size": "MS", "move": "slow_push", "lens_mm": 50,
                       "subject_anchor": "krishna.chest" },
      "applied_tokens": ["eye_pan_lead@svl-v23", "fog_part_reveal@svl-v23"],
      ...
    },
    { /* S07_03: CU on knuckles, dolly-in, silence window, breath lock (3.0-4.8s) */
      "shot_design": { "size": "CU", "move": "dolly_in", "lens_mm": 85,
                       "subject_anchor": "krishna.left_hand.knuckles" },
      "applied_tokens": ["knuckle_dolly_in@svl-v23", "cold_cast_200K@svl-v23",
                          "rim_light_jaw_warm_3500K@svl-v23"],
      "rhythm_overlays": { "silence_window": { "start_ms":3000, "end_ms":3800, "mix":"breath_only" },
                            "breath_lock": { "at_ms":3600, "char":"krishna" } },
      ...
    },
    { /* S07_04: WS descend, tempo-bent first step (4.8-6.0s) */
      "shot_design": { "size": "WS", "move": "static_hold", "lens_mm": 35,
                       "subject_anchor": "krishna.root" },
      "applied_tokens": ["fog_part_reveal_continue@svl-v23", "rope_creak_pan_right_lead@svl-v23"],
      "rhythm_overlays": { "tempo_bend": { "start_ms":4800, "end_ms":5000, "factor":1.15 } },
      ...
    }
  ],

  "reason_trace": [ /* ~25 lines */ ],
  "counterfactual_summary": { /* compact summary */ },
  "engagement_score_predicted": 0.84,
  "sig_blake2b256": "..."
}
```

This is the deliverable. This is the cinema, encoded.

Continue to file 08.
