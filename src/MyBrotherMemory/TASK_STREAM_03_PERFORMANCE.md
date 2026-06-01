# TASK — Stream 3 · Performance / Acting

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 3](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Bpy.V2`, `Runtime.Lipsync.V2`, `Runtime.Motion.V2` |
| Phase | C |
| % complete | **0 %** (Phase A emits stick-figure placeholder) |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- Skinned biped rig (humanoid) with shape-keys.
- Facial rig + **52 ARKit-compatible blendshapes**.
- Real phoneme-driven lipsync (12-channel viseme map, Telugu + English).
- Motion grammar deltas: hesitation, tremor, breath, held beats.
- Eye-focus + attention-driven gaze.
- Cloth / hair driven by emotional state via Bone-Info GN.
- Action Slots for unified emotional state switching.

Spec: [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) §2.

## What code shows today

- `RiggingService/`, `LipSyncService/`, `LipSyncAnimatorService/` are Python-sidecar **stubs** (per service `About.md` files).
- Phase A A2 emits a stick-figure placeholder skeleton in Blender; no skinned mesh, no facial rig, no blendshapes.
- Pae/V1 ships humanoid bmesh emitter + shape-key catalogue at the **proportions level**, not skin-bound.
- No phoneme→viseme channel map exists in code.

## Acceptance criteria

- Skinned humanoid biped builds deterministically from `Pae/V1` humanoid archetype + skin-binding emitter.
- 52 ARKit-blendshape facial rig emits from `Pae/V1` shape-key catalogue.
- Phoneme→12-viseme map locked + tested (Telugu phonemes + English phonemes both produce canonical viseme schedules).
- Motion-grammar primitives `Hesitation, Tremor, Breath, HeldBeat` are sealed records derived from `EmotionTensor` axes.
- Action Slot mechanism wired so a single `EmotionTensor` mutation flips the rig state coherently.
- Reason-trace namespaces: `runtime.bpy.v2.<axis>`, `runtime.lipsync.v2.<axis>`, `runtime.motion.v2.<axis>`.

## Gate

- Determinism test: `(seed, EmotionTensor, phonemeStream)` → byte-identical viseme schedule + identical bone-curve JSON.
- Visual gate: one Telugu line + one English line → emits .blend file with deterministic rig pose; Blender headless render compares Blake2b of frame .pngs across two runs (must match).
- Playwright phase gate (env-flagged).

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/MyBrothersRealHelp/11_CHARACTERS_THAT_ACT.md`, `_moved/docs/runbooks/KRISHNA_RIG_RUNBOOK.md`, `_moved/docs/runbooks/KRISHNA_IDENTITY_RUNBOOK.md`, `_moved/docs/runbooks/TELUGU_VOICE_RUNBOOK.md`, `_moved/docs/runbooks/VOICE_TTS_RUNBOOK.md`, `_moved/docs/runbooks/MOTIF_BINDING_RUNBOOK.md`, `SIL_Research/03_ENGINE_1_EMOTIONAL_TOPOLOGY.md`.
