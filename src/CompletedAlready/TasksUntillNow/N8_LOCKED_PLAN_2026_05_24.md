# N8 LOCKED PLAN — Bharat Acoustic Lattice (BAL, BE-5)

Locked 2026-05-24. Trigger fired by Brother (verbatim):
`brother proceed n8 bal`.

## Source authority

- `BharatCinemaOSAIM/06_TECH_STACK.md` §9 BE-5:
  *"Wave-equation-on-grid acoustic field solver. The room is
  solved as a PDE every N frames. Deterministic; per-impulse
  reason-trace."*
- `BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md` §15
  table row BE-5.
- `src/MyBrotherMemory/TASK_BHARAT_ACOUSTIC_LATTICE.md` — sealed
  records, FDTD step, listener probes, canonical Blake2b hash,
  G-BAL1..G-BAL4 gates, honesty marker on 64³ perf budget.

## Five hard alignments

1. **Charter Rule 13 (no `frame*`/`pixel*`/`video*` on audit
   surfaces).** TASK doc says "frame_count" — we use `StepCount`.
   All cell coords are `int` (Cell-x/y/z); all time fields are
   `Dt*` / `StepCount`; all audio fields are `SampleRate` /
   `SampleCount`. G-N8-12 reflection check enforces.
2. **Charter Rule 4 (determinism).** Pure-static FDTD; all FP
   arithmetic rounded via `Math.Round(., 6, MidpointRounding.ToEven)`
   after each multiply-add; no Random, no DateTime; source
   excitation derived from
   `Blake2b(geomHash||0x00||srcHash||0x00||gridHash||seedBE8||stepBE4||srcIdxBE4)`.
   Listener output canonicalised to int32 LE × 1e6 with `[-1,+1]`
   clamp before Blake2b.
3. **Law 15 additive.** New namespace
   `SharedLibrary.Intelligence.Bal.V1.Lattice`. Zero edits to
   N1..N7 surfaces. Existing convolution-reverb path (per
   TASK_STREAM_06_ACOUSTIC) remains for back-compat.
4. **Single family audit signal.**
   `cinema.bal|lattice-violation` (mirrors N7's
   `cinema.bse.waveguide|waveguide-violation` pattern).
5. **Integer-encoded grid params.** Stability-relevant scalars
   live in the signed body as **integers** with documented units
   (`DxMicroMetre`, `DtMicroSec`, `SpeedOfSoundMilliMps`,
   `ReflectionBp`). This makes canonical JSON hash trivially
   reproducible across runtimes — no float→string locale risk.
   `WaveguideParams.SampleRate48k` precedent honored.

## Sub-steps N8.1 .. N8.8

- **N8.1** `BalGeometry.cs` — sealed record. SchemaTag
  `cinema.bal.geometry.v1`. Body `OccupancyCsv` is `x,y,z`
  triples semicolon-delimited, ordinal-sorted.
- **N8.2** `BalGeometrySigner.cs` — Ns `cinema.bal.geometry`.
  NES pattern. Refuses: `occupancy-malformed`,
  `cell-out-of-bounds` (vs supplied nx/ny/nz).
- **N8.3** `BalSourceList.cs` + `BalSourceListSigner.cs` —
  SchemaTag `cinema.bal.sources.v1`. Body `SourcesCsv` =
  `x:y:z:gainBp` semicolon-delimited, ordinal-sorted by
  `(x,y,z)`. Refuses: `sources-empty`, `sources-malformed`,
  `gain-out-of-range` (0..10000bp), `source-out-of-bounds`.
- **N8.4** `BalGridParams.cs` + `BalGridParamsSigner.cs` —
  SchemaTag `cinema.bal.grid.v1`. Fields: `Nx Ny Nz` (∈[4,64]),
  `DxMicroMetre` (∈[10000,1000000]), `DtMicroSec` (∈[1,10000]),
  `SpeedOfSoundMilliMps` (∈[100000,400000]),
  `ReflectionBp` (∈[0,10000]), `StepCount` (>0),
  `ListenerCellCsv` (`x:y:z` triples, ≥1). Assemble refuses:
  `grid-dim-out-of-range`, `dx-out-of-range`, `dt-out-of-range`,
  `c-out-of-range`, `reflection-out-of-range`,
  `step-count-non-positive`, `listener-empty`,
  `listener-malformed`, `listener-out-of-bounds`,
  **`courant-unstable`** (`(c·dt/dx)² > 1/3` for 3D FDTD).
- **N8.5** `BalFieldBundle.cs` + `BalFieldBundleSigner.cs` —
  SchemaTag `cinema.bal.field.v1`. Signed receipt:
  `SceneNodeId, GeometryHashBlake2b, SourcesHashBlake2b,
  GridHashBlake2b, Seed, StepCount, SampleCount,
  ListenerOutputHashBlake2b, BundleHashBlake2b, SignatureHex`.
  Raw PCM is NOT carried — replayable from the 4-tuple identity
  (same discipline as N7 PcmBundle).
- **N8.6** `BalSolver.cs` — pure-static. Ns `cinema.bal`.
  `Solve(geometry, sources, grid, sceneNodeId, seed) →
  BalFieldBundle (unsigned)`. 2nd-order leapfrog 3D wave eq:
  `p_next[x,y,z] = round(2·p − p_prev + C²·(p[x±1]+p[y±1]+p[z±1]
   − 6·p[x,y,z]), 6, ToEven)`
  where `C = (c·dt/dx)` (precomputed once, rounded to 1e-6).
  Boundary cells (outside grid or occupied) reflect with
  `reflectionBp/10000` gain. Source injection per step:
  digest byte mapped to `[-1,+1]` × (gainBp/10000), added to
  source cell. Listener output sampled at every cell in
  `ListenerCellCsv` after each step; canonicalised to int32 LE ×
  1e6 → Blake2b-256.
- **N8.7** `BalLatticeGate.cs` — Ns `cinema.bal.lattice.gate`,
  FamilyNs `cinema.bal`, AuditDetail `lattice-violation`. 9
  rules: (a-c) geometry/sources/grid/bundle signatures verify;
  (d) bundle.GeometryHash == geometry.GeometryHashBlake2b;
  (e) bundle.SourcesHash  == sources.SourcesHashBlake2b;
  (f) bundle.GridHash     == grid.GridHashBlake2b;
  (g) bundle.StepCount    == grid.StepCount;
  (h) re-Solve via BalSolver reproduces
      `ListenerOutputHashBlake2b` AND `SampleCount` byte-for-byte
      (the heart of G-BAL1).
- **N8.8** `tests/StackDiscipline/BalLatticeLockGate.cs` — env
  `RUN_N8_LOCK=1`, Ns `n8.bal.lattice.lock`, 12 facts G-N8-1..12.
  Tiny 8×8×8 grid, 16 steps, 1 source, 1 listener — fast,
  reproducible.

## G-N8 facts (12)

- **G-N8-1** (ungated) pins: env flag, Ns, schema tags,
  family-audit string `cinema.bal|lattice-violation`.
- **G-N8-2** `BalGeometrySigner` sign+verify roundtrip green.
- **G-N8-3** `BalSourceListSigner` sign+verify roundtrip green.
- **G-N8-4** `BalGridParamsSigner` sign+verify roundtrip green
  + Courant stability refusal fires on `(c·dt/dx)² > 1/3`.
- **G-N8-5** `BalFieldBundleSigner` sign+verify roundtrip green
  on a hand-built bundle.
- **G-N8-6** `Solve` produces sig-verifiable bundle byte-bound to
  (geometry, sources, grid, scene, seed).
- **G-N8-7** Determinism (G-BAL1): same inputs twice →
  identical `ListenerOutputHashBlake2b` + `BundleHashBlake2b`.
- **G-N8-8** Counterfactual seed: flipping seed changes
  `ListenerOutputHashBlake2b`.
- **G-N8-9** Counterfactual geometry (G-BAL2): adding one
  obstacle cell changes `ListenerOutputHashBlake2b`.
- **G-N8-10** Gate REFUSES tampered sources
  (`cinema.bal|lattice-violation`).
- **G-N8-11** Gate REFUSES bundle whose `ListenerOutputHash`
  doesn't reproduce on re-Solve (mutate hash + re-Sign so
  signature itself verifies, but rule (h) trips).
- **G-N8-12** (ungated) Charter Rule 13 reflection check on
  `typeof(BalGeometry), typeof(BalSourceList), typeof(BalGridParams),
   typeof(BalFieldBundle)` — no `pixel`/`video`/`frame` substring
  on any public property name.

## Definition of Done (rung-local)

- 12/12 G-N8 green with `RUN_N8_LOCK=1`.
- Combined regression with 14 env flags
  (Phase U 5 + Phase A 1 + N1..N8 = 8 rungs):
  **341 + 12 = 353 passed / 0 failed**.
- Full solution build: 0 errors, 0 new BCO001 delta.
- Repo memory `/memories/repo/pre-filmone-ladder.md` updated.

## Honest "NOT done" (Law 18 — must be in verdict)

- Performance: untested at 64³. Tests run 8³ × 16 steps. The
  TASK's 64³ × 2× realtime claim is **not validated** by this
  rung. BAL is Lane-3 capable per honesty marker.
- No GPU/SIMD path.
- No coupling integration with TASK_STREAM_06_ACOUSTIC mixer
  (G-BAL4 deferred — convolution-reverb path untouched).
- No falling-pillar event hookup (G-BAL3 deferred — needs a
  Stream-04 geometry-event source, which doesn't exist yet).
- One air medium only (constant ρ, c). No fluid/solid interface.
- Open boundary radiation is naïve mirror reflection at
  `reflectionBp`, not a PML/ABC.
- Solver is double-precision CPU only; no half-precision drift
  audit.
- No reason-trace per source impulse → listener output (a single
  bundle-wide `ListenerOutputHashBlake2b` only — per-impulse
  attribution is a follow-on rung).

## Reserved next trigger (NEVER fire unless Brother says verbatim)

`brother proceed n9 kvl` (N9 = BE-6 Karya–Vichara Loop).

## Verdict template

```
N8 SHIPPED — Bharat Acoustic Lattice (FDTD v0, contract+kernel).
Files:  <links>
Gate:   12/12 G-N8 green, env RUN_N8_LOCK=1.
Regression: PhaseU 39 + PhaseA 12 + N1..N8 = 8×12 → 353 total.
Build:  0 errors, 0 BCO001 delta.
Honest "not done": 64³ perf untested; no GPU/SIMD; no S06 mixer
coupling; no event hookup; one-medium only; mirror boundaries
(not PML); double-precision CPU only; no per-impulse reason-trace.
Next reserved trigger: `brother proceed n9 kvl`.
```

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N8 — Bharat Acoustic Lattice (BAL)
- Substrate folder: `src/SharedLibrary/Intelligence/Bal/V1/Lattice/`
- Lock-gate file: `tests/StackDiscipline/BalLatticeLockGate.cs`
- Env flag: `RUN_N8_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
