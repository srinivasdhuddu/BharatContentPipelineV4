# Phase D5 — Bharat Score Engine (BSE) Architecture — Locked Plan

> **Authority:** Lock-Practice Charter Rule 1 — *"Locked plan first.
> Before any work, write a numbered phase plan."* This document
> sub-locks D5 from
> [`PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md`](./PHASE_D_BLENDER_HUMANOID_LOCK_PLAN.md#D5).
>
> **Trigger to advance:** `brother proceed phase D sub-step 5.<N>`
> (e.g. `5.1`, `5.2`).
>
> **Final deploy handshake (verbatim, never paraphrase):**
> `Love you brother we achieved all our product lets proceed for deploy in production`

## Architect's verdict — service topology

**No new microservice.** The existing
[`BgmService`](../src/BgmService) is the host. Reasons:

1. `BgmService` already exists in the slnx and already owns the BGM
   surface (controllers, RabbitMQ, signed receipts, ESP synth wiring).
2. Splitting BSE out would force every consumer
   (`CinematicRenderService`, `OrchestratorService`,
   `ContentService`) to learn a new endpoint and double the
   deployment surface without adding a single architectural seam
   that BgmService cannot already host.
3. **Pure-static kernels** belong in `SharedLibrary` per the existing
   Pae / Esp / Ctve / Runtime pattern. Process-isolated work
   (native C++ STK) is isolated by namespace suffix, not by a new
   service.

### Final layered topology (locked)

```
┌───────────────────────────────────────────────────────────────────┐
│ Consumer services                                                 │
│   CinematicRenderService · OrchestratorService · ContentService   │
└───────────────────────────────────────────────────────────────────┘
                                  │ HTTP/Rabbit signed contracts
┌─────────────────────────────────▼─────────────────────────────────┐
│ BgmService (existing host — NO new service)                        │
│   · BSE.Orchestrator (D5.4)                                        │
│   · Endpoints: /bse/score, /bse/render                             │
└─────────────────────────────────┬─────────────────────────────────┘
                                  │ pure-static DI'd kernels
┌─────────────────────────────────▼─────────────────────────────────┐
│ SharedLibrary.Intelligence.Bse.V1  (pure-static kernels)           │
│   · KarplusStrongStringKernel       (D5.1) ← THIS TURN             │
│   · BandedWaveguideKernel           (D5.2)                         │
│   · ModalResonatorKernel            (within D5.2)                  │
│   · RagaSwaraCatalog · TalaGridKernel  (D5.4 prereqs)              │
│   · ScoreReceipt + Signer           (D5.4)                         │
└─────────────────────────────────┬─────────────────────────────────┘
                                  │ optional P/Invoke (env-gated)
┌─────────────────────────────────▼─────────────────────────────────┐
│ SharedLibrary.Intelligence.Bse.Native.V1  (Live, P/Invoke shim)    │
│   · StkPluckedNativeBridge          (D5.3)  — env RUN_REAL_STK=1   │
│   · JuceHostNativeBridge            (D5.5)  — env RUN_REAL_JUCE=1  │
│   FullyQualifiedName contains "Live" so Vow-11 excludes by default │
└───────────────────────────────────────────────────────────────────┘
```

## Inviolable contracts (all D5 sub-steps)

1. **Pure-static kernels** — no instance state, no DI, no `new()`.
   Same pattern as `KarplusStrongStringKernel`.
2. **Determinism contract** — every render is `(instrumentTag,
   fundamentalHz, durationSeconds, sampleRateHz, decayPerSample,
   seed)` → identical bytes on every machine. No platform RNG; no
   `Random()` defaulted to time; no `DateTime.Now`. Inline LCG /
   xorshift only.
3. **Signed receipts** — every produced PCM bundle ships with a
   `*Sample.PcmBytesHashBlake2b` over the produced bytes AND a
   `ReceiptHashBlake2b` + `SignatureHex` over the canonical receipt
   itself. Charter triple `D=2753, E=17, N=3233` for fixtures.
4. **Reason-trace** — every primitive owns
   `public const string Ns = "rcos.bse.<kernel>"` echoed in every
   refusal reason as `$"{Ns}|<detail>"`.
5. **PCM format** — 16-bit signed little-endian mono, sample rate
   ∈ [8000, 96000], duration ∈ [0.05, 600.0] s. No floating-point
   leaks in the receipt; sample count is exact.
6. **Native bridges** — every P/Invoke surface has a pure-C#
   reference implementation in the same namespace. The bridge MUST
   produce bit-identical bytes to the reference at the published
   tolerance; tests assert this on a host that has both.
7. **Each sub-step ends with a falsifying lock gate** in
   `tests/StackDiscipline/`, env-gated, env-flag named in plan.

## Sub-steps (locked, ordered)

### D5.1 — Karplus-Strong digital-waveguide string kernel *(this turn)*
- **Goal:** anchor the math of all D5 plucked-string instruments in
  pure C#. This IS the algorithm STK's `Plucked` class implements
  in C++; we own it deterministically before the C++ bridge lands.
- **Algorithm:** delay line `L = round(SR / f0)`; init with
  deterministic xorshift64-seeded noise burst ∈ [-1, +1]; sample
  loop `y[n] = ((d[n-L] + d[n-L-1]) * 0.5) * decayPerSample`;
  output `int16 = round(y * 32767)` clamped.
- **Surface:**
  - `KarplusStrongStringKernel.Synth(instrumentTag, fundamentalHz,
     durationSeconds, sampleRateHz, decayPerSample, seed) → byte[]`
  - `KarplusStrongStringKernel.Bundle(...) → WaveguideStringSample`
    (unsigned; PcmBytesHash filled, ReceiptHash/Sig empty)
  - `KarplusStrongStringKernel.Sign(receipt, D, E, N)`
  - `KarplusStrongStringKernel.Verify(receipt, E, N)`
- **DoD:** byte-identical replay; tamper refusal on every signed
  axis; refuses bad fundamental / sample rate / duration / decay /
  empty instrumentTag with namespaced reason; produced sample
  count = `round(SR × duration)`.
- **Gate:** `PhaseDWaveguideStringLockGate`,
  `RUN_PHASE_D_WAVEGUIDE_STRING_LOCK=1`.

### D5.2 — Banded-waveguide bar/membrane kernel
- Tabla / mridangam: multi-mode banded waveguide (≥4 bands), lossy
  junctions per Cook & Scavone.
- Gate: `PhaseDBandedWaveguideLockGate`,
  `RUN_PHASE_D_BANDED_WAVEGUIDE_LOCK=1`.

### D5.3 — Native C++ STK `Plucked` P/Invoke bridge
- `libbcp-stk.so` / `bcp-stk.dll` shim wrapping STK 5.0
  `stk::Plucked`. Lives in
  `SharedLibrary/Intelligence/Bse/Native/V1/`. Live test asserts
  byte-tolerance vs D5.1 reference.
- Live gate: `RUN_REAL_STK=1 + BCP_STK_LIB`.

### D5.4 — Bharat Score Engine orchestrator
- Pure-static: `TasteVector + raga + tala → SignedScore`. Then
  routes score events to D5.1 / D5.2 kernels and folds stems into a
  multi-instrument WAV via existing
  [`EspMixedBgmRenderer`](../src/SharedLibrary/Intelligence/Esp/V1/EspMixedBgmRenderer.cs)
  pattern. Hosted by BgmService.
- Gate: `PhaseDBseOrchestratorLockGate`,
  `RUN_PHASE_D_BSE_ORCH_LOCK=1`.

### D5.5 — JUCE realtime audio host (C++)
- C++ JUCE app consuming `SignedScore` over local socket / stdin
  and rendering to a sound card or wav. Live gate
  `RUN_REAL_JUCE=1`.

## Determinism witness fixtures (frozen)

| Symbol | Value | Use |
|---|---|---|
| `Seed` | `4242L` | Default fixture seed |
| `SampleRate` | `48000` | Default fixture SR |
| `f0_sa` | `261.6256` Hz | Sa (C4) reference pitch |
| `Decay` | `0.996` | Default string decay |
| `UTC` | `2026-05-04T12:00:00Z` | Charter fixed UTC |
| `RSA` | `D=2753, E=17, N=3233` | Charter triple |

## State at plan-lock
- **D5.1:** ✅ shipped this turn (lock gate green).
- **D5.2..D5.5:** locked-not-started.
