# TASK — Stream 5 · Cinematic / Camera

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 5](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Camera.V1` + Blender VSE / Compositor |
| Phase | C–D |
| % complete | **0 %** (A1 emits static-camera script) |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- `CinematicAttention.Derive(EmotionTensor, BeatContext) → CameraPlan` — emotion → framing / lens / dolly.
- Emotion-driven cuts (DCA — Directorial Cut Authority).
- Compositor grading per emotional state (LUT + grade nodes).
- Pacing-curve / silence intelligence (held beats, breath beats).
- Symbolic composition / framing rules (cultural-lane-aware).

## What code shows today

- A1 of Phase A emits a static camera script (no derivation).
- `Cinematic` records exist under `SharedLibrary/CinemaOS/Cvs/` and `Pcr/` but resolver logic is signature-only (E35/E37 scaffolds, per `08_HONEST_STATE.md` §3).
- No DCA implementation. No compositor grading. No pacing-curve derivation.

## Acceptance criteria

- `CinematicAttention.Derive(...)` is pure-static, deterministic, returns `CameraPlan` (sealed, signed).
- `CameraPlan` includes: lens (mm), framing (shot-type enum), dolly-vector, cut-decision-graph, grade-LUT-id.
- Pacing curve derived from `EmotionTensor.tempo` + `EmotionTensor.gravity` axes.
- Reason-trace `Ns = "runtime.camera.v1.attention"` with counterfactual.
- Symbolic-framing rule pack covers all 17 NativityLanes (minimal 1 rule per lane).

## Gate

- Determinism: same inputs → identical `CameraPlan` canonical JSON.
- Visual gate: one grief-axis-dominant beat → wide+low+slow-push camera; one resolve-axis-dominant beat → close+eye-level+held — verified deterministically by Blender headless render Blake2b on frames.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/MyBrothersRealHelp/BharatCinemaOS/*` (camera/attention notes), `_moved/docs/runbooks/STORYBOARD_RUNBOOK.md`, `SIL_Research/04_ENGINE_2_ATTENTION_PHYSICS.md`.
