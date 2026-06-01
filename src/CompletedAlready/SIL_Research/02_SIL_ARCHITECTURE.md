# 02 — Scene Invention Layer (SIL) · Architecture

> Where SIL sits, what flows through it, what guarantees it makes.

---

## Position in the stack

```
┌──────────────────────────────────────────────────────────────────────────┐
│ INPUT                                                                    │
│  • Thin script (4-8 sentences per scene)                                 │
│  • StoryCategory T1..T13                                                 │
│  • NativityLane N1..N17                                                  │
│  • AudiencePack (Kids / Devotional / Adult / Hero / Explainer / ...)     │
│  • Deterministic seed                                                    │
└──────────────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌──────────────────────────────────────────────────────────────────────────┐
│ LEVEL 1 — DETERMINISTIC SUBSTRATE (SHIPPED, FROZEN)                      │
│  PolicyKernel.Decide(scene)        → AxisWeights                         │
│  EngagementKernel.Score(beats)     → 6-axis score                        │
│  PcduStore (Blake2b-256 cache, RecipeSigner)                             │
└──────────────────────────────────────────────────────────────────────────┘
                              │   (AxisWeights, beats, weights, sceneHash)
                              ▼
┌══════════════════════════════════════════════════════════════════════════┐
║ LEVEL 2.5 — SCENE INVENTION LAYER (THIS FOLDER · NEW)                    ║
║                                                                          ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 1 · Emotional Topology (ET)                          │       ║
║   │  Beat sequence → 5-D affect trajectory (fear/resolve/awe/    │       ║
║   │  grief/anticipation) sampled at 50 Hz over scene duration.   │       ║
║   │  ODE-driven; deterministic from (seed, beats, weights).      │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
║                              │                                           ║
║                              ▼                                           ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 2 · Attention Physics (AP)                           │       ║
║   │  (ET trajectory, scene geometry, character salience) →       │       ║
║   │  gravity-field over each frame; gravity-well selected per    │       ║
║   │  beat. Suspense-pressure / curiosity-gravity formalised.     │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
║                              │                                           ║
║                              ▼                                           ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 3 · Symbolic VFX Language (SVL)                      │       ║
║   │  (ET, AP, category Tx, nativity Ny) → ordered set of         │       ║
║   │  TechniqueTokens drawn from a versioned, signed dictionary.  │       ║
║   │  Each token has counterfactual score (why-not-the-other).    │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
║                              │                                           ║
║                              ▼                                           ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 4 · Soul Rhythm (SR)                                 │       ║
║   │  (ET, beats, score) → silence windows, breath locks, time-   │       ║
║   │  bend coefficients, micro-pause grammar. The invisible       │       ║
║   │  technique. The one nobody has formalised.                   │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
║                              │                                           ║
║                              ▼                                           ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 5 · Directorial Intelligence (DI)                    │       ║
║   │  THE CONDUCTOR. Fuses ET + AP + SVL + SR into one signed     │       ║
║   │  DirectionPlan. Resolves conflicts. Enforces 180° / eye-     │       ║
║   │  line / continuity rules. Emits reason-trace + counter-      │       ║
║   │  factual per shot.                                           │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
║                              │                                           ║
║                              ▼                                           ║
║   ┌──────────────────────────────────────────────────────────────┐       ║
║   │  Engine 6 · Cinematic Discovery (CD) — runs offline          │       ║
║   │  A/B searches new TechniqueToken combinations. Scores via    │       ║
║   │  EngagementKernel + (optional) VLM critic. Wins promoted     │       ║
║   │  to dictionary at versioned bumps. Self-evolving craft.      │       ║
║   └──────────────────────────────────────────────────────────────┘       ║
╚══════════════════════════════════════════════════════════════════════════╝
                              │
                              ▼ Signed DirectionPlan (PCDU node, content-addressed)
┌──────────────────────────────────────────────────────────────────────────┐
│ LEVEL 1 — INTERPRETERS + RENDERER (SHIPPED)                              │
│  F1 (Full 3D)   ← reads DirectionPlan, enforces cues                     │
│  F4 (NPR)       ← reads DirectionPlan, enforces cues                     │
│  F18 (Toon)     ← reads DirectionPlan, enforces cues                     │
│  F25 (Child)    ← reads DirectionPlan, enforces cues                     │
│  Blender render → frames → ffmpeg → mp4                                  │
│  PcduStore: provenance, replay, audit                                    │
└──────────────────────────────────────────────────────────────────────────┘
                              │
                              ▼
                          ┌───────┐
                          │ mp4   │  bit-identical from same (seed,sceneHash)
                          └───────┘
```

---

## Why SIL lives behind PolicyKernel, not in front

This is the most important architectural fact in this folder.

**SIL is proposal-only.** It does not decide *what* the story is or *who* it serves. Those decisions live in PolicyKernel (weights) and PcduStore (the story PCDU). SIL only decides *how the chosen scene is told*.

If SIL ever tries to override PolicyKernel, our deterministic contract breaks. So SIL is fed weights and constrained by them. The conductor (DI) treats `PolicyKernel.Decide()` output as **hard constraints**.

This satisfies Cognitive Lock constraint #1: *Behind determinism, never in front, proposal-only, scored.*

---

## The DirectionPlan PCDU node

Every output of SIL is a `DirectionPlan` — a new PCDU node type, content-addressed and signed exactly like every other PCDU.

```jsonc
// PCDU type: DirectionPlan@v0
{
  "type": "DirectionPlan",
  "version": "v0",
  "scene_id": "S07_valley_descent",
  "scene_hash": "blake2b256:...",          // hash of input Scene PCDU
  "kernel_version": "sil-2026-05.E5-5.v0", // SIL bundle version
  "dictionary_version": "svl-dict-v23",    // SVL dictionary snapshot
  "seed": 14771,

  "emotional_topology": { /* engine 1 output */ },
  "attention_field":    { /* engine 2 output */ },
  "symbolic_tokens":    [ /* engine 3 output */ ],
  "soul_rhythm":        { /* engine 4 output */ },
  "shots":              [ /* engine 5 output: per-shot directives */ ],

  "reason_trace": [ /* ordered VL.cog.sil.* strings */ ],
  "counterfactual_summary": { /* what we did NOT pick and by how much */ },

  "policy_weights_used": { /* echoed PolicyKernel snapshot */ },
  "engagement_score_predicted": 0.84,
  "engagement_score_thresholds": { "min": 0.78 },

  "sig_blake2b256": "...",
  "produced_at_utc": "2026-05-21T00:00:00Z" // fixture-fixed
}
```

The interpreter does not need to know how SIL chose any cue. It just **obeys**. If interpreter cannot honour a cue (e.g. F25 child-pack disallows cold-cast cue), it rejects with a `DirectionPlan` rejection envelope and a different SIL run produces a kid-safe plan. (See file 13.)

---

## Data contract — what each engine consumes and emits

| Engine | Reads | Emits | Lines of code (estimate) |
|--------|-------|-------|--------------------------|
| **1 · Emotional Topology** | Beats, PolicyKernel weights, NativityLane, seed | `affect_trajectory` (5 channels × 50 Hz × duration) | ~600 LoC C# + 30 tests |
| **2 · Attention Physics** | trajectory, scene geometry, character salience, seed | `attention_field` (gravity wells per beat) | ~700 LoC + 35 tests |
| **3 · Symbolic VFX Lang** | trajectory, attention_field, Tx, Ny, dictionary | ordered `TechniqueToken[]` per shot | ~500 LoC + 40 tests |
| **4 · Soul Rhythm** | trajectory, beats, audio mood | `silence_windows`, `time_bends`, `breath_locks` | ~400 LoC + 25 tests |
| **5 · Directorial Intelligence** | all above + PolicyKernel weights | signed `DirectionPlan` | ~800 LoC + 50 tests |
| **6 · Cinematic Discovery** | dictionary, engagement scores, optional VLM critic | new `TechniqueToken` candidates, dictionary version bumps | ~500 LoC + 20 tests (runs offline) |

**Total estimate**: ~3,500 LoC, ~200 tests. Shippable in 7 phases (E5.5 → E5.11). See file 14.

---

## Determinism walkthrough (proof by trace)

Given identical inputs, SIL must produce identical output. Trace:

```
Scene PCDU  ──(canonical-json + blake2b256)──►  scene_hash = H_s
seed                                            seed = s
SIL bundle version                              kernel_version = K
SVL dictionary version                          dictionary_version = D

cache_key = blake2b256(H_s || s || K || D)

if cache_key in PcduStore:
    return cached DirectionPlan       // bit-identical
else:
    plan := Engine1..Engine5 (no clock, no RNG except seeded LCG, no IO)
    plan.sig := RecipeSigner.Sign(plan, RSA_PRIV)
    PcduStore.Put(cache_key, plan)
    return plan
```

Every randomness source inside engines pulls from `SeedService(s, axis_salt)` where `axis_salt ∈ { 0x53, 0x49, 0x4C, ... }` (S, I, L, ...). No `DateTime.UtcNow`. No `Guid.NewGuid()`. No filesystem reads inside engines.

This is the same determinism contract that holds for EngagementKernel today. SIL extends it; it does not break it.

---

## Where it connects to shipped code

| Shipped artifact | SIL touchpoint |
|------------------|----------------|
| `src/SharedLibrary/Intelligence/Pcdu/*` | DirectionPlan is a new PCDU node type. Read-only consumer. |
| `src/SharedLibrary/Intelligence/Engagement/EngagementKernel.cs` | SIL calls `Score(beats_with_techniques)` to validate engagement uplift. Read-only consumer. |
| `src/SharedLibrary/Intelligence/Pinterp/PolicyKernel.cs` | SIL reads `AxisWeights` snapshot. Read-only consumer. |
| `RecipeSigner` (Blake2b-256 + textbook RSA) | DirectionPlan signed with same scheme. Reused. |
| `src/SharedLibrary/Intelligence/Telemetry/*` | SIL writes `sil.invented_token_count`, `sil.dictionary_version`, `sil.engagement_uplift` metrics. |
| `src/SharedLibrary/Intelligence/Pinterp/F18_TooN.cs`, `F25_Child.cs`, future `F1_*`, `F4_*` | Each interpreter gets a new `ApplyDirectionPlan(plan)` method. Adds enforcement. |

**Frozen shipped code (Innovation P1–P6, Cognitive P7–P12) gets ZERO edits.** SIL is purely additive. New namespace: `BCP.V3.SharedLibrary.Intelligence.Sil`.

---

## The "no story in the scene but invention fills it" answer

You said, brother:

> *"there will be no story in the scene but will be required some inventions where screen play and magics can be filled to make scene can dive to the story can be justified finally etc"*

Yes. That is exactly what SIL does. The scene PCDU carries only:
- Who is there
- Where they are
- What they do (verbs)
- What they feel (5-D target)

It does **not** carry the cinematic techniques. SIL invents those. Different runs with different dictionary versions invent differently. The story-arc justification emerges because **SIL also reads neighbouring scenes via PcduStore.FindChildren** and ensures techniques echo / counterpoint across scenes (see file 06 on Soul Rhythm, the inter-scene rhythm grammar).

A "B-roll filler cinematic" (T11) scene with no dialogue and no character action still gets SIL-authored technique — fog drift, light shift, a held breath at the cut — that makes it earn its place in the longer arc.

That is the answer.

Continue to file 03.
