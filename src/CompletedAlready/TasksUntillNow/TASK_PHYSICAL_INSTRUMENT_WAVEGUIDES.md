# TASK_PHYSICAL_INSTRUMENT_WAVEGUIDES (BSE-Audio — companion to BE-10)

> **Why this exists separately:** The score is one problem (BSE-Conductor). The *sound* is another. This file specifies the deterministic physical synthesis of Indian classical instruments — the layer that decides whether the music feels real or fake.
> **AIM ref:** [`10_INNOVATIONS_BEYOND_RESEARCH.md` §17](../../BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md).

## The structural choice

There are exactly four ways to make instrument audio. Brother should know which we picked and why.

| Approach | Examples | Realism | Replayable | License | Pick? |
|---|---|---|---|---|---|
| Sample library | Native Instruments Spitfire, Sample Modeling, Heavyocity | Excellent for piano, poor for sitar gamak | Yes (file playback) | Heavily encumbered | **No** |
| Frequency-modulation synth | Yamaha DX7-style | Cartoonish for Indian instruments | Yes | Free | No |
| Neural codec generation | Suno / Udio / MusicGen | Variable; cannot bind to a score | No | Encumbered weights | **No** |
| **Physical modelling — digital waveguides** | Smith ('92), Karplus-Strong ('83), Karjalainen Helsinki group, Pierre Cochereau | Best for plucked / blown / struck instruments **including gamak**, since gamak emerges from the physics, not from a sample loop | **Yes — deterministic on parameters** | **Free** (algorithms published) | **YES** |

Digital waveguide synthesis solves the 1-D wave equation on a delay-line model of the resonating object (string, air column, membrane). It is the standard physics-based audio synthesis technique. The reason it is rarely used commercially is *not* quality — it is that sample libraries shipped earlier and the market settled. For Indian classical instruments, where the **gamak (microtonal glide) and meend (slide) emerge naturally from the string physics**, waveguide synthesis is structurally superior to sampling.

## Scope

### 1. Instrument bank (six models for Film#1)

| Instrument | Physics | Bharat shorthand |
|---|---|---|
| **Sitar** | Plucked string + sympathetic strings + curved bridge (jawari) → spectral broadening | `BseSitar` |
| **Bansuri** (bamboo flute) | Air column + edge tone source + finger-hole modulation | `BseBansuri` |
| **Veena** (Saraswati veena) | Plucked string + gourd resonator + frets | `BseVeena` |
| **Mridangam** | Two membranes + air cavity coupling + tonal/atonal heads | `BseMridangam` |
| **Tabla** | Membrane with central paste (syahi) → tunable harmonic series | `BseTabla` |
| **Tanpura** | Drone string + jawari → sustained spectral wash | `BseTanpura` |

Each instrument is a `pure-static` sealed kernel with named parameters (string length, tension, damping coefficient, bridge geometry, jawari curve).

### 2. Types

- `WaveguideInstrumentId` enum.
- `WaveguideParams` sealed record per instrument (e.g., `SitarParams(stringTension, sympatheticCount, jawariCurvature)`).
- `WaveguideKernel` pure-static — `Synthesize(ScoreEvent[], WaveguideParams, sampleRate, seed) → PcmBuffer`. Deterministic.
- `PcmBuffer` sealed record — `(SamplesF32, SampleRate, ChannelCount, Seed, BundleHash, Signature)`.

### 3. Waveguide algorithm — sitar example (the others are variants)

A sitar string is modelled as a bidirectional delay line with:

- **Pluck excitation:** triangular displacement injected at pluck position.
- **Bridge filter:** low-pass IIR with the jawari curvature shaping the rolloff (this is what produces the buzzing brilliance unique to sitar).
- **Sympathetic strings:** N additional delay lines coupled to the main string via a small mixing matrix. They resonate when their natural frequency matches a partial of the main pitch — the "sitar shimmer" emerges automatically.
- **Gamak (meend):** smooth change of delay-line length over time. **This is the part that sample libraries cannot do.** A meend from `Ga` to `Ma` is a *continuous* delay-length change, not a pitch crossfade.

Deterministic FP rounding to `1e-6` after each sample, per Charter Rule 4.

### 4. Mridangam example — membrane physics

Mridangam membrane is modelled as a 2-D waveguide mesh (Smith, Van Duyne '93). The central syahi paste *changes the membrane's mode structure* so the lowest modes become harmonically related (a tuned drum). That mode structure is exactly what gives the mridangam its characteristic tonal `nam` strike vs the unloaded `chappu` strike. Both emerge from one mesh with one paste-mass parameter.

### 5. Determinism contract

- Same `(ScoreEvent[], WaveguideParams, sampleRate, seed)` → byte-identical PCM bytes across machines.
- No `DateTime.Now`, no `Random()` without seed, no GPU. Pure CPU SIMD (preferred .NET 10 `Vector256<float>`).
- All FP rounded to `1e-6` after each sample to neutralize x87/SSE/AVX rounding-mode differences.

### 6. Performance budget

- 1 second of stereo 48 kHz audio = 96,000 samples × 2 channels.
- Sitar (50 delay lines incl. sympathetics): budget ≤ 5 ms per audio second on a 3070 / Ryzen 9.
- Mridangam mesh (32×32 grid): budget ≤ 15 ms per audio second.
- Full 6-instrument scene mix: ≤ 50 ms per audio second → 20× realtime headroom.

If a budget cannot be hit, the instrument drops to a precomputed-impulse-convolved approximation **with the gamak/meend still computed exactly** (the perceptually critical part stays exact).

## Definition of Done

- All 6 instruments ship as `pure-static` kernels with `Ns = "VL.score.bse.<instrument>";`
- Determinism gate: 1000 reruns of a 10-second `BseScoreBundle` → identical PCM hash.
- Quality gate: a brother-locked 60-second "Film#1 opening cue" rendered through BSE+Waveguides receives a brother-signed approval marker before Film#1 ships.
- Gamak/meend test: render a `Ga→Ma` meend on sitar; spectrogram shows continuous pitch glide, not a crossfade.
- Tamper test: flip one byte in `WaveguideParams` → load fails with signed refusal.

## Falsifying gates

- **G-WG1:** Determinism — identical hashes across 1000 reruns + across Linux x64 / Windows x64.
- **G-WG2:** Gamak continuity — spectrogram bin-by-bin pitch trajectory has no discontinuity > 5 cents per frame.
- **G-WG3:** Sympathetic resonance — striking `Sa` on the main string excites measurable energy in the sympathetic string tuned to `Pa` (the perfect fifth).
- **G-WG4:** Mridangam mode tuning — `nam` strike has harmonic ratios 1:2:3:4 within ±1% (Raman's classical result, demonstrating the tuned-drum property).
- **G-WG5:** Brother approval marker present on the 60-second Film#1 opening cue render.

## Dependencies

- [TASK_BHARAT_SCORE_ENGINE.md](./TASK_BHARAT_SCORE_ENGINE.md) — score input.
- [TASK_BHARAT_ACOUSTIC_LATTICE.md](./TASK_BHARAT_ACOUSTIC_LATTICE.md) — mixing into room reverb.

## Phase

D-E. Trigger phrase: `brother proceed waveguides`.

## Honesty marker

Quality is a **craft + iteration** problem on top of correct physics. The physics is well-published since the 1990s; the craft is per-instrument parameter tuning (jawari curve, syahi mass, bansuri edge geometry). Expect 2-3 iterations per instrument with a real musician in the loop before brother-approval. **Without that iteration, the waveguide output will still sound "synthy" even though the algorithm is right.** This is the realistic cost line — and it is dramatically cheaper than licensing Native Instruments or training a Suno-class model. Status: **not started**.

## Reference reading (public papers — no subscriptions)

- Karplus & Strong, *Digital Synthesis of Plucked-String and Drum Timbres* (Computer Music Journal, 1983).
- Smith, *Physical Modeling Using Digital Waveguides* (CMJ 16(4), 1992).
- Van Duyne & Smith, *Physical Modeling with the 2-D Digital Waveguide Mesh* (ICMC 1993).
- Karjalainen et al., *Plucked-String Models: From the Karplus-Strong Algorithm to Digital Waveguides and Beyond* (CMJ 22(3), 1998).
- Raman, *The Indian Musical Drums* (Proc. Indian Acad. Sci., 1934) — for mridangam mode tuning.
- Maestre et al., *Sympathetic string modelling on the sitar* — Sound and Music Computing 2007/2008 era proceedings.

All freely accessible from any academic mirror or arXiv-style host. No paid subscriptions.
