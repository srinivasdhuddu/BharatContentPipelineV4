# N7 LOCKED PLAN — Physical-Instrument Waveguides Contract (2026-05-24)

> Rung **N7** of `PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md`.
> Trigger fired (verbatim, brother): `brother proceed n7 waveguides`.
> Source: AIM **§17 Bharat Score Engine (audio half)** of
> `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` and
> the engineering brief
> `src/MyBrotherMemory/TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES.md`.

## What §17 + TASK say, exactly

> *"Digital waveguide synthesis solves the 1-D wave equation on a
> delay-line model of the resonating object. The reason it is
> rarely used commercially is NOT quality — it is that sample
> libraries shipped earlier. For Indian classical instruments,
> where gamak / meend emerge naturally from the string physics,
> waveguide synthesis is structurally superior to sampling."*
> *"Same (ScoreEvent[], WaveguideParams, sampleRate, seed) →
> byte-identical PCM bytes across machines. All FP rounded to 1e-6
> per sample."*

The TASK lists 5 falsifying gates G-WG1..G-WG5. **N7 ships the
contract layer that makes G-WG1 (determinism) and G-WG5 (signed
brother-approval marker shape) expressible**, plus the first real
physics kernel: a closed-form **Karplus–Strong plucked-string** for
`bse-sitar-v0`. Sympathetic strings, jawari, meend, 2-D mesh, the
other 5 instruments, and real timbre tuning are **honestly deferred
to follow-up rungs** (per TASK's own "Honesty marker": *"craft +
iteration on top of correct physics"*).

## Five hard alignments (must hold)

1. **Consumes N6 BseScoreBundle byte-for-byte.** Render is keyed by
   `bundle.ScoreEventsCanonicalCsv`. The PCM bundle binds
   `ScoreHashBlake2b == bundle.BundleHashBlake2b`. No new score
   semantics — N6 is the source of truth.
2. **Charter Rule 13: no `pixel`/`video`/`frame` substrings on any
   audit-surface property.** `SampleRate`, `SampleCount`, `Channels`,
   `TickMilli`, `DurationMilli` only. No `frameSize`, no
   `videoSampleRate`, no `pixelDepth`.
3. **Charter Rule 4 (determinism contract): every sample rounded to
   1e-6 after each multiply-add** to neutralise SSE/AVX rounding
   drift across machines. Hash is computed over the canonical
   int32 little-endian (sample × 1e6) byte stream.
4. **Law-15 additive.** New namespace
   `SharedLibrary.Intelligence.Bse.V1.Waveguide`. Nothing in
   `Intelligence/Bse/V1/Conductor/**` or earlier is modified.
5. **Single family audit signal.**
   `cinema.bse.waveguide|waveguide-violation` is the *only* signal
   the orchestrator listens for from the waveguide subsystem.

## Sub-steps (in order)

| Step | File | Purpose |
|---|---|---|
| N7.1 | `WaveguideInstrumentTag.cs` | Static catalogue of 6 instrument tags: `bse-sitar-v0`, `bse-bansuri-v0`, `bse-veena-v0`, `bse-mridangam-v0`, `bse-tabla-v0`, `bse-tanpura-v0`. Constant `Implemented = bse-sitar-v0` (the only physics this rung ships). |
| N7.2 | `WaveguideParams.cs` | Sealed record `(Schema, InstrumentTag, SampleRate, ChannelCount, ParamsBodyJson, ParamsHashBlake2b, SignatureHex)`. SchemaTag `cinema.bse.waveguide.params.v1`. |
| N7.3 | `WaveguideParamsSigner.cs` | NES signer; Ns `cinema.bse.waveguide.params`. Refuses instrument tag not in catalogue, sampleRate ∉ {22050, 44100, 48000}, channelCount ∉ {1,2}, empty body. |
| N7.4 | `PcmBundle.cs` | Sealed record `(Schema, SceneNodeId, ScoreHashBlake2b, ParamsHashBlake2b, InstrumentTag, SampleRate, ChannelCount, SampleCount, Seed, PcmHashBlake2b, BundleHashBlake2b, SignatureHex)`. SchemaTag `cinema.bse.pcm.v1`. Raw PCM NOT carried — only its Blake2b. Replayable on demand. |
| N7.5 | `PcmBundleSigner.cs` | NES signer; Ns `cinema.bse.pcm`. |
| N7.6 | `WaveguideSynth.cs` | Ns `cinema.bse.waveguide`. `Render(score, parameters, sceneNodeId)` → unsigned PcmBundle. Closed-form Karplus–Strong: per event, seed-burst delay line of length `L = round(sampleRate/f)`, recursion `y[n] = 0.5*(buf[n-L] + buf[n-L-1])`, summed into mix; every sample clamped to `[-1, +1]` and rounded to 1e-6. Excitation burst derived from Blake2b(score-hash || params-hash || seed || event-index). |
| N7.7 | `WaveguideSynthGate.cs` | Ns `cinema.bse.waveguide.gate`. Family signal `cinema.bse.waveguide|waveguide-violation`. Eight rules: score verify, params verify, pcm verify, scoreHash bind, paramsHash bind, instrumentTag bind, sampleRate bind, **PcmHashBlake2b reproduces** when re-rendered. |
| N7.8 | `tests/StackDiscipline/WaveguideSynthLockGate.cs` | 12 facts G-N7-1..G-N7-12 under env `RUN_N7_LOCK=1`, Ns `n7.waveguide.lock`. |

## 12 falsifying contracts (G-N7-1..G-N7-12)

| ID | What it falsifies |
|---|---|
| G-N7-1 | Pins: namespaces, schema tags, env flag, catalogue size = 6, `Implemented == "bse-sitar-v0"`. |
| G-N7-2 | `WaveguideParamsSigner` sign+verify roundtrip green. |
| G-N7-3 | `PcmBundleSigner` sign+verify roundtrip green on a hand-built bundle. |
| G-N7-4 | `Render` produces a sig-verifiable PCM bundle byte-bound to (score, params, scene, seed). |
| G-N7-5 | **Determinism (G-WG1 contract):** same (score, params, seed) twice → identical `PcmHashBlake2b` AND identical `BundleHashBlake2b`. |
| G-N7-6 | Counterfactual: flipping `Seed` changes `PcmHashBlake2b`. |
| G-N7-7 | Counterfactual: a different score (different beat ticks) changes `PcmHashBlake2b`. |
| G-N7-8 | `SampleCount > 0` and `SampleCount` exactly equals `ceil(maxEndTickMilli × sampleRate / 1000)`. |
| G-N7-9 | Gate REFUSES tampered params (`waveguide-violation`). |
| G-N7-10 | Gate REFUSES PCM bundle bound to a DIFFERENT score (`waveguide-violation`). |
| G-N7-11 | Gate REFUSES PCM bundle whose `PcmHashBlake2b` does not reproduce on re-render (`waveguide-violation`). |
| G-N7-12 | Charter Rule 13: no `pixel`/`video`/`frame` substrings on any public property of `WaveguideParams`, `PcmBundle`. |

## Done = all of:

- 12/12 G-N7 green under `RUN_N7_LOCK=1`.
- Combined StackDiscipline regression with 13 env flags
  (PhaseU 5 + PhaseA 1 + N1..N7) → **341 passed / 0 failed**
  (was 329 after N6; +12).
- Full solution `dotnet build BharatContentPipelineV3.slnx` → 0
  errors, 0 BCO001 delta.

## Honest "NOT done" (verdict marker, must be repeated)

- 5 of 6 instrument kernels (bansuri, veena, mridangam, tabla,
  tanpura) — only tag stubs declared, no physics yet.
- Sympathetic strings, jawari bridge filter, meend/gamak continuous
  delay-length modulation (the parts that make sitar sound like
  sitar, per TASK).
- 2-D digital waveguide mesh (mridangam/tabla membrane physics).
- SIMD `Vector256<float>` optimisation; current kernel is scalar.
- Real-musician timbre iteration loop ("synthy until 2-3 iterations
  per instrument" — TASK Honesty marker).
- Brother-signed 60-second Film#1 opening cue approval (G-WG5).
- BAL room-acoustics mix (N8).

## Verdict template

```
N7 SHIPPED — Waveguide Synth Contract (sitar v0 only).
Files:  <links>
Gate:   12/12 G-N7 green, env RUN_N7_LOCK=1.
Regression: PhaseU 39 + PhaseA 12 + N1..N7 = 7×12 → 341 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": <list above>.
Next reserved trigger: `brother proceed n8 bal`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N7 — Physical-Instrument Waveguides
- Substrate folder: `src/SharedLibrary/Intelligence/Bse/V1/Waveguide/`
- Lock-gate file: `tests/StackDiscipline/WaveguideSynthLockGate.cs`
- Env flag: `RUN_N7_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
