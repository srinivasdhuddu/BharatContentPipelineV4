# 12 — Scene Invention Layer (SIL)

← Back to [AIM.md](./AIM.md)

## 1. What SIL is

The Scene Invention Layer sits **between** `PolicyKernel.Decide(scene)` and `Renderer.Render(scene)`. It bridges a thin scene beat (mood + intent + camera frame + cue list) into **shot-level cinematic technique** — the kind a junior film school will not produce, but a senior director, sound designer, editor, and DP team will.

**Locked principle (Law 19, Law 11):** SIL is deterministic, signed, reason-traced. It **proposes**; the kernel decides. SIL never overrides determinism.

## 2. The six engines

| # | Engine | Role | `Ns` |
|---|---|---|---|
| 1 | **Emotional Topology Engine** | Compute the emotional field gradient over the scene timeline | `VL.cog.sil.topology` |
| 2 | **Attention Physics Engine** | Compute the audience attention vector and its inertia | `VL.cog.sil.attention` |
| 3 | **Symbolic VFX Language Engine** | Choose symbolic visual motifs that compress emotional meaning | `VL.cog.sil.symbol` |
| 4 | **Soul Rhythm Engine** | Compute the breathing rhythm of the scene — silences, escalations, held beats | `VL.cog.sil.rhythm` |
| 5 | **Directorial Intelligence Engine** | Apply continuity rules, validate cinematic legality, propose master decisions | `VL.cog.sil.di.continuity` + `VL.cog.sil.di.validate` |
| 6 | **Cinematic Discovery Engine** | Search the cinematic possibility space for superior alternatives within budget | `VL.cog.sil.discovery` |

## 3. Engine contract (common to all six)

Every SIL engine implements:

```csharp
public sealed record SilEngineProposal(
    SilEngineId Engine,
    string Ns,                                       // VL.cog.sil.<axis>
    IReadOnlyList<SilProposal> Proposals,            // ranked
    SilProposal? Counterfactual,                     // road not taken
    string ReasonTrace,                              // Ns-tagged
    byte[] CanonicalHash,                            // Blake2b-256
    byte[] Signature                                 // RSA over CanonicalHash
);
```

Each proposal carries a **score** + a **counterfactual** + a **reason-trace** that begins with the engine's `Ns`. The kernel may accept, reject, or downgrade. Acceptance signs the proposal into the parent `PerformancePlan`.

## 4. Worked example — the rope-valley scene

A simple beat: *"Character crosses a rope bridge over a foggy valley, scared of falling, decides to push through."*

| Engine | Without SIL | With SIL |
|---|---|---|
| Topology | Linear fear → resolve | Fear curve oscillates with each step; pre-decision dip, post-decision rise |
| Attention | Static centre-frame | Attention pulled to character's hand grip → planks → abyss → distant goal |
| Symbol | None | Mist rising = unknown; far light = goal; rope fraying = stakes |
| Rhythm | Continuous walking | 3-beat hesitation, 1 long held breath at midpoint, accelerating final steps |
| DI continuity | Standard mid-shot | Eyeline match to abyss → CU on hand → wide reveal of conquered distance |
| Discovery | (none) | Propose alternative: replace the bridge with a beam over fire — score against engagement / continuity / budget |

Each proposal is signed. The PolicyKernel applies hard policy constraints (audience rating, cultural lane fidelity, budget) and either accepts, replaces, or downgrades.

## 5. Why SIL is a layer, not "more rules in the kernel"

The kernel must remain **stateless and pure**. SIL is where heuristic and learned reasoning lives behind the kernel's contract surface. Removing SIL produces a still-deterministic, still-shippable Cinema OS — just cinematically thinner. Keeping SIL produces senior-director-level technique within the same determinism contract.

The architectural rule: **SIL proposes, the kernel disposes.** SIL never bypasses the kernel; the kernel never reaches into SIL state.

## 6. Floating-point determinism inside SIL

SIL engines run heuristics that necessarily use floating-point math. The discipline:

- Each engine's canonical-JSON-serialised proposal **rounds floats to 1 × 10⁻⁶** before hashing.
- Deferred-divide pattern in emitted Python: every constant is an integer divided at runtime (`<n> / 255.0`, `math.radians(<int_deg>)`) so the C# emitter never serialises a float.
- Engine seed: derived from `JobId + StageId + EngineId` so two engines do not collide on RNG draws.

## 7. Integration points

| SIL engine | Reads from | Writes into |
|---|---|---|
| Topology | ENS tensor sample window | `PerformancePlan.EmotionalTopologyCurve` |
| Attention | `PerformancePlan.CameraPath` proposal | `PerformancePlan.AttentionVector` |
| Symbol | `PerformancePlan.EnvironmentSpec` + style profile | `PerformancePlan.SymbolicMotifs` |
| Rhythm | `PerformancePlan` beat list | `PerformancePlan.PacingCurve` |
| DI | Whole `PerformancePlan` | `PerformancePlan.ContinuityVerdict` |
| Discovery | Whole `PerformancePlan` + budget | Alternate `PerformancePlan` candidates |

All seven outputs are signed sub-bundles of the parent `PerformancePlan` hash.

## 8. Falsifying gates

See [18_FALSIFIABLE_GATES.md](./18_FALSIFIABLE_GATES.md). Each SIL engine has at least one falsifying test:

- ET gate: two ENS curves with different peaks produce **measurably different** topology proposals.
- AP gate: two attention sinks of equal magnitude produce a **single resolved** attention vector with reason-trace explaining the resolution.
- SVL gate: emotion=grief produces a different symbolic-motif set than emotion=awe.
- SR gate: rhythm proposal is byte-identical across machines for the same seed.
- DI gate: a deliberately illegal cinematic input (e.g., 180-line crossed) is rejected with a `Ns`-tagged reason.
- CD gate: discovery returns at least one alternative within budget, signed and ranked.

## 9. Status

Plan locked. Build not started. Trigger phrase: `brother proceed real cinema os`. See [09_ROADMAP.md](./09_ROADMAP.md) Roadmap D.

---

## 10. SIL determinism contract — the five hard constraints

> **Amended 2026-05-22** after a file-by-file audit of `src/CompletedAlready/_moved/src/MyBrothersRealHelp/12_DETERMINISM_REASON_TRACE_CONTRACT.md`. SIL inherits the same five constraints that anchor the Cognitive Intelligence Layer in BCP-V3, restated here for the SIL surface.

1. **SIL lives BEHIND determinism, never in front.** SIL emits proposals (`DirectionPlan`, `WorldReactionTrack`, `PerformanceTrack`). `PolicyKernel` + `EngagementKernel` score them. **SIL never randomly mutates inputs. SIL never reads a clock. SIL never reads from network at runtime.** Determinism trumps creativity.
2. **Seed-replayable cache.** Cache key:
   ```
   cache_key = blake2b256( seed
                         ‖ scene_pcdu_hash
                         ‖ sil_kernel_version
                         ‖ svl_dictionary_version )
   ```
   Hit → return cached `DirectionPlan` + tracks. Miss → compute + store + sign. Floats rounded to `1 × 10⁻⁶` after each engine output (no FP drift across machines).
3. **Reason-trace + counterfactual on every output.** Every shot in `DirectionPlan` carries `reason_trace[]` with ≥ 3 entries drawn from the sub-namespaces `VL.cog.sil.{topology, attention, symbol, rhythm, di.continuity, di.validate, world, character, discovery}`. Every shot carries a non-empty `counterfactual_summary`. Scene-level `reason_trace[]` summarises top decisions.
4. **Privacy budget — N/A at SIL.** SIL is fully synthetic. No viewer biometrics, no personal data. The constraint is satisfied **by absence, explicitly**. If a future phase adds viewer-state feedback, the budget becomes live and SIL must integrate it (frozen scope → `NaN` + frozen reason).
5. **Signed provenance.** Every PCDU node SIL emits is signed: `canonical_json(node) → blake2b256 → RSA-sign(D=2753, E=17, N=3233 for fixtures)`. `sig_blake2b256` is mandatory on every emitted record. Verification round-trip is a build gate. `SilBundleHash` accumulates into the parent `ProvenanceClaim`.

---

## 11. The `SilBundle` (sealed-record signature anchor)

```csharp
namespace Runtime.Sil.V1;

public sealed record SilBundle(
    string Type,                            // "SilBundle"
    string Version,                         // "v0"
    string SceneId,
    string KernelVersion,                   // "sil-2026-05.E5-5.v0"
    string DictionaryVersion,               // "svl-v23"
    long   Seed,
    DirectionPlan Direction,
    WorldReactionTrack World,
    IReadOnlyList<PerformanceTrack> Characters,
    string BundleHashBlake2B256,
    string SigBlake2B256,
    DateTime ProducedAtUtc);
```

Sealed, primary-constructor only (Charter Rule 6). No mutation post-construction. Canonical-JSON + Blake2b-256 + RSA-sign via `RecipeSigner`. The `SilBundle` is the **final emitted artefact per scene**, and `BundleHashBlake2B256` rolls into the parent `ProvenanceClaim`.

---

## 12. Worked reason-trace fixture (S07_03 — rope-grip on a valley edge)

This is the **acceptance shape** for every shot's `reason_trace[]`. The shipped SIL must reproduce this trace byte-identically from the locked seed + svl-v23 dictionary.

```
VL.cog.sil.topology: scene baseline N7-secular-T7-mythology-hero;
  at beat rope_grip (t=3000): impulse fear+0.45, resolve+0.10 (lane: nativity N7);
  RK4 sample at t=3600 → {fear:0.62, resolve:0.55, awe:0.18, anticipation:0.71};
  dominant axes: fear, anticipation, resolve; mode: "climb-into-resolve".

VL.cog.sil.attention: gravity field G(x,y,t) computed at t=3600;
  candidate wells {face: 0.61, knuckles: 0.76, rope_knot: 0.58};
  rival_delta(knuckles-face)=0.15 (>threshold 0.10) → winner=knuckles;
  shot subject_anchor=arjuna.left_hand.knuckles.

VL.cog.sil.symbol: token search from svl-v23; 3 tokens applied:
  knuckle_dolly_in (0.91), cold_cast_200K (0.83), rim_light_jaw_warm_3500K (0.74);
  dropped: halo_divine_4500K (N7 secular damper).

VL.cog.sil.rhythm: tension curve peaks at t≈4400ms (pre-step);
  silence_window [3000..3800]ms mix=breath_only (pre_grip_tension);
  breath_lock at 3600 char=arjuna audio_event=exhale_held window_ms=80;
  cut_affordances at 3850 strength=0.78, 5350 strength=0.65.

VL.cog.sil.di.continuity: subject_screen_direction=right (matches S07_02);
  eye_line locked to rope_knot below-right; no 180° violation.

VL.cog.sil.di.validate: synthetic engagement re-score using shipped EngagementKernel:
  composite 0.84; threshold 0.78 → PASS; emit shot record.

VL.cog.sil.world: ambient_kelvin 5500→4180; wind_speed 1.2→0.71;
  rumble_low_freq 0→0.42; fog_density_low 0.30→0.52.

VL.cog.sil.character: walk(0..2400, cautious) → look_at(rope_anchor, -200ms lead)
  → grip(rope.knot_top, intensity 0.85) → exhale(0.9, 240ms) at 3600
  → tremble(left_hand, amp 0.7, 1200ms) at 3000; emo envelopes from ET.

VL.cog.sil.discovery: not invoked (runtime path; dictionary frozen at svl-v23).
```

Counterfactual fixture (must round-trip):

```jsonc
"counterfactual_summary": {
  "shot_design_alt":  { "alt_move": "static_hold",         "delta": -0.07 },
  "token_alt":        { "instead_of": "knuckle_dolly_in",
                        "alt": "wide_static_hold",         "delta": -0.12 },
  "rhythm_alt":       { "without_silence_window":          "delta": -0.16 },
  "world_alt":        { "without_ambient_cool":            "delta": -0.04 },
  "character_alt":    { "without_tremble":                 "delta": -0.05 }
}
```

---

## 13. Negative invariants (sandboxed test)

The shipped SIL must demonstrably **not** do any of the following:

- Randomness without a seed lineage.
- Reads from clock / network / filesystem-mtime / process-id / hostname.
- Floating-point reductions without explicit rounding policy.
- Mutation of shipped runtime structures (`PolicyKernel.AxisWeights`, `EngagementKernel` salts).
- `--no-verify` or `--force` in any tooling SIL invokes.

A sandbox-style unit test enforces every bullet.
