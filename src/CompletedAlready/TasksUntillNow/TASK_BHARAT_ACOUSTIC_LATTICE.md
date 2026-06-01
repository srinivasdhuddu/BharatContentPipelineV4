# TASK_BHARAT_ACOUSTIC_LATTICE (BAL — BE-5)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md).

## Why this exists

Film and game audio use convolution reverb (one impulse response per "room" sampled in advance). The room cannot **react** to scene state — a falling pillar, an opening door, an Antaranga emerging — without authoring a new IR. BAL solves the wave equation on a coarse grid every N frames so the acoustic field is a true function of current scene geometry + sources. Deterministic, signed, reason-traced.

## Scope

1. `AcousticGrid` sealed record — 3-D grid `(nx, ny, nz)` of pressure + velocity at time `t`. Signed.
2. `BalSolver` pure-static — explicit finite-difference time-domain (FDTD) step. `Step(grid_t, geometry, sources, dt) → grid_{t+1}`. Deterministic floats rounded to `1e-6` after each step (per Charter Rule 4 / CIL §10).
3. `BalImpulseSource` — point or extended source with reason-trace tag (e.g., `"krishna.flute@vrindavan.S07"`).
4. `BalListenerProbe` — virtual microphone(s) at character ear positions. Outputs per-frame audio sample with `(x, y, z, gain, delay)` derived from grid state.
5. `BalCanonicalHash` — blake2b256 over canonical concat (geometry hash ‖ source-list hash ‖ dt ‖ grid resolution ‖ seed). Used as CIL cache key.
6. Coupling: BAL output is mixed into the existing acoustic pipeline ([TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md)) as an additional bus. The convolution-reverb path remains for backwards compatibility; BAL is preferred for any scene with dynamic geometry.

## Definition of Done

- `BalSolver.Step` deterministic across machines (FDTD with fixed FP rounding policy).
- Replay test: re-solve a 60-frame scene → byte-identical grid hashes at every frame.
- Signed BAL bundle per scene: `(initial_grid, geometry_hash, source_list_hash, frame_count, sample_outputs_hash, signature)`.
- Reason-trace `Ns = "VL.acoustic.bal";` echoed.
- Performance budget: solver runs at ≤ 2× realtime on a 64³ grid on a 3070 GPU; ≤ 8× realtime on CPU. Documented in CI.
- Coupling test: a falling-pillar event triggers a measurable BAL pressure spike at the listener probe; the spike is reason-traced to the event.

## Falsifying gates

- **G-BAL1:** Deterministic FDTD across 1000 reruns → identical grid hash.
- **G-BAL2:** Tampered geometry → BAL canonical hash changes; cache miss + signed audit.
- **G-BAL3:** Falling-pillar event reflected in listener output; reason-trace links event → grid → output.
- **G-BAL4:** Coupling with [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) verified — single mixed output stream signed end-to-end.

## Dependencies

- [TASK_STREAM_04_ENVIRONMENT.md](./TASK_STREAM_04_ENVIRONMENT.md) (geometry hash source)
- [TASK_STREAM_06_ACOUSTIC.md](./TASK_STREAM_06_ACOUSTIC.md) (mixer integration)

## Phase

E-F. Trigger phrase: `brother proceed acoustic lattice`.

## Honesty marker

True wave-equation acoustics is rarely shipped because it's expensive. The performance budget gate above is the honest cost line. If the 64³ × 2× realtime budget cannot be hit on a 3070, BAL is a Lane-3 feature, not Lane-1. Status: **not started**.
