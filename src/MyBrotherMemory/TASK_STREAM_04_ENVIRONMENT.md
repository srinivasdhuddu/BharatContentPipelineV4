# TASK — Stream 4 · Environment / World Participation

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 4](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Env.V1` + Blender templates |
| Phase | C–D |
| % complete | **0 %** ([EnvironmentFactoryService](../EnvironmentFactoryService/About.md) emits scaffold templates only) |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- Geometry-Nodes procedural ecosystem (Blender 5.1+).
- Wind / fog / particles **react to ENS** (emotional state drives environmental parameters).
- Light Linking for character-specific divine illumination.
- Symbolic environmental motion (rivers slow on grief, banners ripple on resolve, etc.).
- `EnvironmentParticipation.Derive(EmotionTensor, BeatContext) → EnvironmentDelta` — pure-static, deterministic, signed.

Spec: [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §1.

## What code shows today

- `EnvironmentFactoryService/` is a Python sidecar stub that emits scaffold templates only (per its `About.md`).
- No Geometry-Nodes templates checked in.
- No ENS → environmental-parameter mapping exists.
- `MEI` (Mythological Environmental Interaction) listed in E36 as scaffolded only (2–3 files).

## Acceptance criteria

- `EnvironmentParticipation.Derive(...)` is pure-static, deterministic, returns `EnvironmentDelta` (sealed, signed).
- At least 5 GN-driven parameters wired: wind-vector, fog-density, particle-rate, river-speed, banner-amplitude.
- Light Linking emitter generates per-character key/fill/rim links from `PerformancePlan`.
- One symbolic motion rule per (StoryCategory, NativityLane) cell that exercises it.
- Reason-trace `Ns = "runtime.env.v1.participation"` with counterfactual branch.

## Gate

- Determinism: same `(EmotionTensor, BeatContext, Seed)` → identical `EnvironmentDelta` canonical JSON.
- Visual gate: one Tiruvannamalai night-pradakshina shot → Blender headless render with EnvironmentDelta applied → frame Blake2b stable across two runs.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/MyBrothersRealHelp/10_INTERACTIVE_WORLDS.md`, `_moved/docs/runbooks/STORYBOARD_RUNBOOK.md`, `_moved/docs/visual-identity-reference-board.md`, `_moved/docs/visual-identity-reference-board/*`.
