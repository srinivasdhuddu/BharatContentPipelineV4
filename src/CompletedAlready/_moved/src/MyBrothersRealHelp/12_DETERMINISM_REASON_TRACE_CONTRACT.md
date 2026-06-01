# 12 — Determinism + Reason-Trace Contract (SIL Edition)

> SIL must obey the same five CIL hard constraints that anchor BCP-V3. This file states them explicitly, with worked traces.

---

## The five hard constraints (re-stated for SIL)

### 1. SIL lives BEHIND determinism, never in front.
SIL emits proposals (DirectionPlan, WorldReactionTrack, PerformanceTrack). PolicyKernel + EngagementKernel score them. Interpreters render them. **SIL never randomly mutates inputs. SIL never reads a clock. SIL never reads from network at runtime.** Determinism trumps creativity.

### 2. Seed-replayable cache.
Cache key:
```
cache_key = blake2b256( seed
                      ‖ scene_pcdu_hash
                      ‖ sil_kernel_version
                      ‖ svl_dictionary_version )
```
Hit → return cached DirectionPlan + tracks. Miss → compute + store + sign. No floating-point drift across machines (use deterministic-FP guard: round to 1e-6 after each engine output).

### 3. Reason-trace + counterfactual on every output.
- Every shot in DirectionPlan has `reason_trace[]` with ≥ 3 entries from sub-namespaces `VL.cog.sil.{topology,attention,symbol,rhythm,di.continuity,di.validate,world,character,discovery}`.
- Every shot has a non-empty `counterfactual_summary`.
- Aggregate scene-level `reason_trace[]` summarises top decisions.

### 4. Privacy budget — N/A at SIL.
SIL is fully synthetic. No viewer biometrics. No personal data. The constraint is satisfied by absence — and explicitly so. If a future Cinema OS phase adds viewer-state feedback (E5.13+), the constraint becomes live and SIL must integrate the budget (frozen scope → NaN + frozen reason).

### 5. Signed provenance.
Every PCDU node SIL emits is signed:
- `canonical_json(node) → blake2b256 → RSA-sign(D=2753, E=17, N=3233 for fixtures; real keys for production)`.
- `sig_blake2b256` field on every emitted record.
- Verification round-trip tested as a gate.
- `CognitiveBundleHash` (or its SIL analogue `SilBundleHash`) accumulated into the parent ProvenanceClaim.

---

## Worked reason-trace — the rope/valley scene S07_03

```
VL.cog.sil.topology: scene baseline N7-secular-T7-mythology-hero;
  initial state {fear:0.05, resolve:0.40, awe:0.10, grief:0.0, anticipation:0.50};
  at beat rope_grip (t=3000): impulse fear+0.45, resolve+0.10 (lane: nativity N7);
  RK4 sample at t=3600 → {fear:0.62, resolve:0.55, awe:0.18, grief:0.0, anticipation:0.71};
  dominant axes: fear, anticipation, resolve; mode: "climb-into-resolve".

VL.cog.sil.attention: gravity field G(x,y,t) computed at t=3600;
  candidate wells {face: 0.61, knuckles: 0.76, rope_knot: 0.58};
  rival_delta(knuckles-face)=0.15 (>threshold 0.10) → winner=knuckles;
  E(t)=1.42 (||da/dt||=0.42, α=1.0); lead-look planted at t=2400 (-1200ms);
  shot subject_anchor=krishna.left_hand.knuckles.

VL.cog.sil.symbol: token search from svl-v23;
  candidates ranked by alignment·intensity + nativity_bonus(N7) − 0.4·cliché_penalty:
    knuckle_dolly_in        0.91  ← chosen
    cold_cast_200K          0.83  ← chosen
    rim_light_jaw_warm_3500K 0.74 ← chosen (no conflict)
    fog_drift_low           0.69  ← dropped (already applied at scene-level, not shot-level)
    halo_divine_4500K       0.55  ← dropped (N7 secular damper)
  3 tokens applied; cliché_taxes increment by Δ each.

VL.cog.sil.rhythm: tension curve peaks at t≈4400ms (pre-step);
  silence_window scheduled [3000..3800]ms mix=breath_only (pre_grip_tension);
  breath_lock at 3600 char=krishna audio_event=exhale_held window_ms=80;
  tempo_bend at [4800..5000] factor=1.15 (first_step_dread);
  cut_affordances at 3850 strength=0.78, 5350 strength=0.65.

VL.cog.sil.di.continuity: subject_screen_direction=right (matches S07_02);
  eye_line of krishna locked to rope_knot below-right; no 180° violation;
  beat rope_grip fully contained within shot S07_03.

VL.cog.sil.di.validate: synthetic engagement re-score using shipped EngagementKernel:
  anticipation 0.81, rewardDensity 0.42, curiosityGradient 0.55,
  motionSatisfaction 0.71, cognitiveLoad 0.32, rhythmLock 0.88, composite 0.84;
  threshold 0.78 → PASS; emit shot record.

VL.cog.sil.world: ambient_kelvin 5500→4180 (cool with fear);
  wind_speed 1.2→0.71 (fear stills wind);
  rumble_low_freq 0.0→0.42 (anticipation + fear bed);
  fog_density_low 0.30→0.52 (anticipation pull).

VL.cog.sil.character: verb_timeline:
  walk(0..2400, cautious gait),
  look_at(rope_anchor, -200ms lead),
  grip(rope.knot_top, intensity=0.85 from AP well 0.76·1.12),
  exhale(duration=240, depth=0.9) at 3600,
  tremble(left_hand, amp=0.7, ms=1200) at 3000;
  facial held_breath ramp [3600..3840];
  emo_fear envelope from ET; emo_resolve envelope from ET.

VL.cog.sil.discovery: not invoked (runtime path, dictionary frozen at svl-v23).
```

---

## Worked counterfactual — same shot

```jsonc
"counterfactual_summary": {
  "shot_design_alt": {
    "alt_move": "static_hold",
    "composite_score_delta": -0.07,
    "why": "lose dolly-in arousal contribution; rhythm uplift partially compensates"
  },
  "token_alt": {
    "instead_of": "knuckle_dolly_in",
    "alt": "wide_static_hold",
    "composite_score_delta": -0.12,
    "why": "AP gravity well favours close-up; wide drops motionSatisfaction"
  },
  "rhythm_alt": {
    "without_silence_window": -0.16,
    "why": "anticipation envelope collapses without pre-grip silence"
  },
  "world_alt": {
    "without_ambient_cool": -0.04,
    "why": "fear axis fails to phase-couple with light"
  },
  "character_alt": {
    "without_tremble": -0.05,
    "why": "fear loses embodied expression"
  }
}
```

This is the audit trail. Critics can falsify. Brother can verify. Replayers can reproduce.

---

## What is provably NOT in SIL outputs

- No randomness without a seed lineage.
- No reads from clock / network / filesystem-mtime / process-id / hostname.
- No floating-point reductions without explicit rounding policy.
- No mutation of shipped runtime structures (PolicyKernel.AxisWeights, EngagementKernel salts).
- No bypass of `--no-verify` or `--force` in tooling.

These are negative invariants enforced by a sandbox-style unit test (file 13 Gate G).

---

## The SIL bundle signature (sealed record sketch)

```csharp
namespace BCP.V3.SharedLibrary.Intelligence.Sil;

public sealed record SilBundle(
    string Type,                       // "SilBundle"
    string Version,                    // "v0"
    string SceneId,
    string KernelVersion,              // "sil-2026-05.E5-5.v0"
    string DictionaryVersion,          // "svl-v23"
    long   Seed,
    DirectionPlan Direction,
    WorldReactionTrack World,
    IReadOnlyList<PerformanceTrack> Characters,
    string BundleHashBlake2B256,
    string SigBlake2B256,
    DateTime ProducedAtUtc);
```

Sealed, primary-constructor only (Rule 6). No mutation post-construction. Canonical-json + Blake2b-256 + RSA-sign via `RecipeSigner`.

Continue to file 13.
