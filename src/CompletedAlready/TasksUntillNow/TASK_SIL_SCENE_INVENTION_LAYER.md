# TASK — Scene Invention Layer (SIL) · 6 Cinematic Engines

| Field | Value |
|---|---|
| AIM ref | [`12_SCENE_INVENTION_LAYER.md`](../../BharatCinemaOSAIM/12_SCENE_INVENTION_LAYER.md), [`18_FALSIFIABLE_GATES.md` §8 G7](../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md) |
| Trigger | `brother proceed real cinema os` |
| Where | new `Runtime.Sil.V1` namespace; sits **between** `PolicyKernel.Decide(scene)` and `Renderer.Render(scene)` |
| Phase | D (after Stream 1 + Stream 2 land) |
| % complete | **0 %** (plan locked; build not started) |
| Verdict | **NOT ACHIEVED** |

## Locked principle (Law 19, Law 11)

SIL **proposes**; the kernel **disposes**. SIL is deterministic, signed, reason-traced. SIL never overrides determinism and never bypasses the kernel; the kernel never reaches into SIL state.

## The six engines

| # | Engine | Role | `Ns` |
|---|---|---|---|
| 1 | **Emotional Topology Engine (ET)** | Compute the emotional field gradient over the scene timeline | `VL.cog.sil.topology` |
| 2 | **Attention Physics Engine (AP)** | Compute the audience attention vector and its inertia | `VL.cog.sil.attention` |
| 3 | **Symbolic VFX Language Engine (SVL)** | Choose symbolic visual motifs that compress emotional meaning | `VL.cog.sil.symbol` |
| 4 | **Soul Rhythm Engine (SR)** | Compute the breathing rhythm of the scene — silences, escalations, held beats | `VL.cog.sil.rhythm` |
| 5 | **Directorial Intelligence Engine (DI)** | Apply continuity rules, validate cinematic legality, propose master decisions | `VL.cog.sil.di.continuity` + `VL.cog.sil.di.validate` |
| 6 | **Cinematic Discovery Engine (CD)** | Search the cinematic possibility space for superior alternatives within budget | `VL.cog.sil.discovery` |

## Common engine contract (all six)

```csharp
public sealed record SilEngineProposal(
    SilEngineId Engine,
    string Ns,                                  // VL.cog.sil.<axis>
    IReadOnlyList<SilProposal> Proposals,       // ranked
    SilProposal? Counterfactual,                // road not taken
    string ReasonTrace,                         // Ns-tagged
    byte[] CanonicalHash,                       // Blake2b-256
    byte[] Signature                            // RSA over CanonicalHash
);
```

Each proposal carries **score + counterfactual + reason-trace**. The kernel may accept, reject, or downgrade. Acceptance signs the proposal into the parent `PerformancePlan`.

## Integration points

| Engine | Reads from | Writes into |
|---|---|---|
| Topology (ET) | ENS tensor sample window | `PerformancePlan.EmotionalTopologyCurve` |
| Attention (AP) | `PerformancePlan.CameraPath` proposal | `PerformancePlan.AttentionVector` |
| Symbol (SVL) | `PerformancePlan.EnvironmentSpec` + style profile | `PerformancePlan.SymbolicMotifs` |
| Rhythm (SR) | `PerformancePlan` beat list | `PerformancePlan.PacingCurve` |
| DI | Whole `PerformancePlan` | `PerformancePlan.ContinuityVerdict` |
| Discovery (CD) | Whole `PerformancePlan` + budget | Alternate `PerformancePlan` candidates |

## Floating-point determinism (Charter rule)

- Each engine's canonical-JSON-serialised proposal rounds floats to **1 × 10⁻⁶** before hashing.
- Deferred-divide pattern in emitted Python: integers divided at runtime (`<n> / 255.0`, `math.radians(<int_deg>)`).
- Engine seed: derived from `JobId + StageId + EngineId` so two engines never collide on RNG draws.

## SIL determinism contract — the five hard constraints (re-stated for SIL)

SIL obeys the same 5 CIL constraints that anchor BCP-V3:

1. **SIL lives BEHIND determinism, never in front.** SIL emits proposals (`DirectionPlan`, `WorldReactionTrack`, `PerformanceTrack`). `PolicyKernel` + `EngagementKernel` score them. SIL never randomly mutates inputs. SIL never reads a clock. SIL never reads from network at runtime. Determinism trumps creativity.
2. **Seed-replayable cache.** Cache key:
   ```
   cache_key = blake2b256( seed
                         ‖ scene_pcdu_hash
                         ‖ sil_kernel_version
                         ‖ svl_dictionary_version )
   ```
   Hit → return cached `DirectionPlan` + tracks. Miss → compute + store + sign. Floats rounded to 1 × 10⁻⁶ after each engine output (no FP drift across machines).
3. **Reason-trace + counterfactual on every output.** Every shot in `DirectionPlan` has `reason_trace[]` with ≥ 3 entries from sub-namespaces `VL.cog.sil.{topology,attention,symbol,rhythm,di.continuity,di.validate,world,character,discovery}`. Every shot has a non-empty `counterfactual_summary`. Scene-level `reason_trace[]` summarises top decisions.
4. **Privacy budget — N/A at SIL.** SIL is fully synthetic. No viewer biometrics, no personal data. Satisfied by absence, explicitly. If a future Cinema OS phase adds viewer-state feedback (E5.13+), the constraint becomes live and SIL must integrate the budget (frozen scope → NaN + frozen reason).
5. **Signed provenance.** Every PCDU node SIL emits is signed: `canonical_json(node) → blake2b256 → RSA-sign(D=2753, E=17, N=3233 for fixtures)`. `sig_blake2b256` field on every emitted record. Verification round-trip is a gate. `SilBundleHash` accumulates into the parent `ProvenanceClaim`.

## The `SilBundle` (sealed record — the signature anchor)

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

Sealed, primary-constructor only (Charter Rule 6). No mutation post-construction. Canonical-JSON + Blake2b-256 + RSA-sign via `RecipeSigner`.

## Worked reason-trace (S07_03 — Arjuna's rope-grip on the valley edge)

This is the **acceptance shape** for every shot's `reason_trace[]`. The full worked trace + counterfactual is the test fixture this task must produce a green check on:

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
  "shot_design_alt":  { "alt_move": "static_hold",       "delta": -0.07 },
  "token_alt":        { "instead_of": "knuckle_dolly_in",
                        "alt": "wide_static_hold",       "delta": -0.12 },
  "rhythm_alt":       { "without_silence_window":         "delta": -0.16 },
  "world_alt":        { "without_ambient_cool":           "delta": -0.04 },
  "character_alt":    { "without_tremble":                "delta": -0.05 }
}
```

## Negative invariants (sandboxed test)

- No randomness without a seed lineage.
- No reads from clock / network / filesystem-mtime / process-id / hostname.
- No floating-point reductions without explicit rounding policy.
- No mutation of shipped runtime structures (`PolicyKernel.AxisWeights`, `EngagementKernel` salts).
- No `--no-verify` or `--force` in any tooling SIL invokes.

## Acceptance criteria

- All 6 engines compile as pure-static, deterministic, sealed-record-producing modules under `Runtime.Sil.V1`.
- Every proposal carries the signature graph above (canonical-JSON + Blake2b + RSA fixture `D=2753, E=17, N=3233`).
- Kernel-decision pathway: `PolicyKernel.Resolve(...)` consumes `SilEngineProposal[]`, picks one, signs the chosen branch + the rejected branches into the parent `PerformancePlan`.
- `SilBundle` sealed record (above) is the **final emitted artefact** per scene; `BundleHashBlake2B256` rolls into parent `ProvenanceClaim`.
- The S07_03 rope-grip worked trace + counterfactual round-trips through canonical-JSON without drift and verifies under the RSA fixture.
- Reason-trace test asserts ≥ 3 entries per shot, drawn from the 9 locked sub-namespaces; missing counterfactual is a build failure.

## Gates (G7 from `18_FALSIFIABLE_GATES.md`)

- **ET gate** — two ENS curves with different peaks produce **measurably different** topology proposals.
- **AP gate** — two attention sinks of equal magnitude produce a single resolved attention vector with reason-trace explaining the resolution.
- **SVL gate** — emotion=grief produces a different symbolic-motif set than emotion=awe.
- **SR gate** — rhythm proposal byte-identical across machines for the same seed.
- **DI gate** — a deliberately illegal cinematic input (180-line crossed) is rejected with a `Ns`-tagged reason.
- **CD gate** — discovery returns ≥ 1 alternative within budget, signed and ranked.

Plus Playwright phase gate (env-flag `RUN_SIL=1`) capturing one hero screenshot per engine into a SIL story file.

## Source documents this task absorbed

`_moved/CompletedAlready/SIL_Research/01..09_*.md`, `SIL_Research/14_ROADMAP_PHASES_E5_5_TO_E5_11.md`, `SIL_Research/15_SMART_RENT_VS_OWN_MATRIX.md`, `SIL_Research/16_OWN3D_CHILD_HANDSHAKE.md`, `SIL_Research/17_OPEN_QUESTIONS_FOR_BROTHER.md`, `SIL_Research/20_TRANSLATION_FANOUT.md` — all signed-deleted via [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md).
