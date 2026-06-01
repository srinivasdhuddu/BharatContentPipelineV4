# TASK_RASA_AWARE_SAMPLER (RAS — BE-3)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md).

## Why this exists

Path-tracer samplers (Cycles, OptiX, Embree) distribute samples uniformly or by importance maps unaware of cinematic attention. RAS biases samples toward the regions the audience will actually look at — derived from E37 DCA `AttentionVector` — without breaking determinism. Outcome: 30–50% fewer total samples for equal perceptual quality, deterministic on seed.

## Scope

1. `AttentionImportanceMap` sealed record — 2-D grid of `(x, y) → weight ∈ [0, 1]`, signed. Sourced from E37 DCA per shot.
2. `RasSamplePlanner` pure-static — input: `(seed, AttentionImportanceMap, totalBudgetSamples)`. Output: `IReadOnlyList<(pixelX, pixelY, sampleIndex)>` — the **exact deterministic sample dispatch order**. Same seed + same map → byte-identical order.
3. Sampler integration: a Cycles / OptiX kernel plugin (or a CPU fallback) consumes the planned dispatch order. Builds without modifying the engine source — uses the engine's sample-callback hook.
4. `Ns = "VL.render.sampler.ras";` echoed in every per-shot `Reason`.
5. Quality measurement: per-shot SSIM / LPIPS vs uniform sampler at equal sample count. Quality at 50–70% sample budget must match uniform at 100%.

## Definition of Done

- `RasSamplePlanner` deterministic across machines and runs.
- 5-shot benchmark in CI: SSIM ≥ uniform-sampler SSIM at half the sample budget.
- Reason-trace per shot carries: `"ras-weight-map-hash"`, `"ras-budget-pct"`, `"ras-attention-peak-xy"`.
- Tamper test: flip one byte in `AttentionImportanceMap` → `RasSamplePlanner` produces a different dispatch order traceable to the tampered region; sig verification fails upstream.

## Falsifying gates

- **G-RAS1:** Same `(seed, map)` → byte-identical dispatch order across 1000 runs.
- **G-RAS2:** SSIM benchmark: RAS @ 50% budget ≥ uniform @ 100% budget on Film#1 fixture shot.
- **G-RAS3:** Reason-trace presence enforced as a per-shot invariant.

## Dependencies

- [TASK_EPIC_DERIVATIONS_E35_E51.md](./TASK_EPIC_DERIVATIONS_E35_E51.md) (E37 DCA `AttentionVector` source)
- [TASK_BHARAT_PIXEL_FORMAT.md](./TASK_BHARAT_PIXEL_FORMAT.md) (BPF reason-trace tile binding)

## Phase

D. Trigger phrase: `brother proceed ras`.

## Honesty marker

The render-time cut is the claim. The proof is the SSIM benchmark in CI. Until that benchmark is green on a Film#1 fixture, the claim is unproven. Status: **not started**.
