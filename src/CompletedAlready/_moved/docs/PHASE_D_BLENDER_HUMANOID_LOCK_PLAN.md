# Phase D — Real Blender Humanoid Runtime — Locked Plan

> **Authority:** Lock-Practice Charter Rule 1 — *"Locked plan first.
> Before any work, write a numbered phase plan with: goal, stages,
> Definition of Done, Playwright/test gate. Commit it. Never
> deviate."*
> 
> **Trigger to advance:** `brother proceed phase D sub-step <N>` (one
> sub-step at a time, no batching).
> 
> **Final deploy handshake (verbatim, never paraphrase):**
> `Love you brother we achieved all our product lets proceed for deploy in production`

## Honest substrate audit (V5l-truth, 2026-05-23)

Phase D is NOT bare ground. The following ships today:

| Layer | File | Status |
|---|---|---|
| Deterministic proportions | [HumanoidProportions.cs](../src/SharedLibrary/Intelligence/Pae/V1/HumanoidProportions.cs) | ✅ shipped, locked by PaeTests |
| 11-bone armature + bmesh script | [HumanoidBmeshEmitter.cs](../src/SharedLibrary/Intelligence/Pae/V1/HumanoidBmeshEmitter.cs) | ✅ shipped |
| Render emitter (camera + sun + EEVEE Next) | [HumanoidStickfigureRender.cs](../src/SharedLibrary/Intelligence/Pae/V1/HumanoidStickfigureRender.cs) | ✅ shipped |
| 12 viseme + 8 emotion shape-keys | [HumanoidShapeKeyCatalog.cs](../src/SharedLibrary/Intelligence/Pae/V1/HumanoidShapeKeyCatalog.cs) | ✅ shipped (20 of 52 target) |
| Real bpy subprocess runner | [BlenderRunner.cs](../src/SharedLibrary/Intelligence/Runtime/Bpy/V1/BlenderRunner.cs) | ✅ shipped, honest fallback |
| Live subprocess driver | [BlenderSubprocessDriver.cs](../src/SharedLibrary/RenderDispatch/Live/BlenderSubprocessDriver.cs) | ✅ shipped (`RUN_REAL_BLENDER=1`) |
| RabbitMQ job service | [RabbitMqBlenderJobService.cs](../src/CinematicRenderService/Services/Blender/RabbitMqBlenderJobService.cs) | ✅ shipped |
| Phoneme aligner | [PhonemeAligner.cs](../src/SharedLibrary/Intelligence/Phoneme/V1/PhonemeAligner.cs) | ✅ shipped (Epic L3) |

## Phase D sub-steps (locked, ordered)

### D1 — ARKit 52-blendshape catalog *(this turn)*
- **Goal:** extend the humanoid face-rig vocabulary from 20 → 52
  channels, matching Apple's `ARFaceAnchor.BlendShapeLocation` spec
  byte-for-byte so any ARKit-trained model or motion-capture stream
  drives our humanoid by string match.
- **Scope:** pure-static catalog only. No Blender invocation yet, no
  emitter changes yet, no phoneme rewiring yet. D1 is the
  vocabulary anchor.
- **DoD:**
  1. `ArkitBlendshapeCatalog.Channels.Length == 52`.
  2. All 52 names match Apple spec verbatim (`browDownLeft`,
     `browInnerUp`, …, `tongueOut`).
  3. Deterministic ordering — alphabetical within sub-region groups.
  4. `Schema == "rcos.pae.humanoid.arkit-blendshapes.v1"`.
  5. `Ns == "rcos.pae.arkit"`.
- **Gate:** `PhaseDArkitBlendshapesLockGate` with env
  `RUN_PHASE_D_ARKIT_LOCK=1`.

### D2 — Phoneme→ARKit weighted map *(next turn)*
- **Goal:** deterministic pure-static map taking each of the 12
  existing visemes + 8 emotions → weighted dictionary over the 52
  ARKit channels.
- **DoD:** every viseme + emotion maps only into the 52 names; all
  weights `∈ [0,1]`; ordering canonical; map round-trips through
  Blake2b-256 hash byte-identically.
- **Gate:** `PhaseDPhonemeToArkitLockGate`,
  `RUN_PHASE_D_PHONEME_MAP_LOCK=1`.

### D3 — Blendshape keyframe emitter
- **Goal:** convert an aligned phoneme stream (from
  `PhonemeAligner.Align`) into a deterministic timeline of (frame,
  blendshape, weight) tuples consumable by the bpy emitter.
- **DoD:** signed `ArkitBlendshapeKeyframeBundle` receipt;
  byte-identical replay; tamper-refusal on every axis; integrates
  with existing `TrackCompiler` viseme path.
- **Gate:** `PhaseDBlendshapeKeyframeLockGate`,
  `RUN_PHASE_D_KEYFRAMES_LOCK=1`.

### D4 — Real Blender humanoid E2E smoke
- **Goal:** when Blender is on PATH, run the full pipeline (D1+D2+D3
  → bpy script → real `blender --background --python` → PNG bytes)
  and verify the rendered PNG carries a non-trivial face shape under
  D3's keyframes.
- **DoD:** Live integration test gated on
  `RUN_REAL_BLENDER=1 + RUN_PHASE_D_E2E=1`; signed
  `Phase D RenderedArtifact`; honest skip when Blender absent.
- **Gate:** `PhaseDRealBlenderE2ELiveTests`.

### D5 — JUCE/STK waveguide BGM synth bridge *(multi-turn, real C++)*
- Real engineering, no lock shortcut. Sub-locked:
  - **D5.1** — Deterministic pure-C# Karplus-Strong digital-waveguide
    string kernel (`KarplusStrongStringKernel`). This IS the math
    STK's `Plucked` class implements in C++; we anchor it in pure
    C# first so the contract is replayable BEFORE the C++ bridge
    lands. Produces 16-bit mono PCM bytes; signed
    `WaveguideStringSample`; Blake2b-256 byte-identical replay.
    Gate: `PhaseDWaveguideStringLockGate`,
    `RUN_PHASE_D_WAVEGUIDE_STRING_LOCK=1`. *(this turn)*
  - **D5.2** — Banded-waveguide bar/membrane kernel for tabla / mridangam
    (multi-mode resonator, lossy junctions).
  - **D5.3** — Native C++ STK `Plucked` bridge via P/Invoke
    (`libbcp-stk.so` / `bcp-stk.dll`). Live tests gated on
    `RUN_REAL_STK=1` + `BCP_STK_LIB`.
  - **D5.4** — Bharat Score Engine (BSE) orchestrator: raga-aware
    `TasteVector → SignedScore → instrument routing →
    multi-instrument PCM mix`. Signed `ScoreReceipt`.
  - **D5.5** — JUCE realtime audio host (C++) consuming the signed
    score; live integration gated on `RUN_REAL_JUCE=1`.

### D6 — Geometry-Nodes ecosystem emitter
- Pure-static GN Python emitter for trees / water / fire / cloth.

### D7 — Procedural shader VFX runtime
- Eevee Next shader nodegroup library + emitter.

## Inviolable rules (echo of Lock-Practice Charter)
- No `--force`, no `--no-verify`, no `--allow-empty`.
- Charter RSA triple `D=2753, E=17, N=3233` for fixtures.
- All randomness through deterministic kernels (no platform RNG).
- Reason-trace `Ns` on every primitive, echoed in every refusal.
- Sealed records + primary ctors; pure-static kernels only.
- Each sub-step ends with a falsifying lock gate.
- Truthful verdicts — name fake-only layers explicitly.

## State at plan-lock
- **D1:** ✅ shipped this turn (lock gate green).
- **D2..D7:** locked-not-started.
