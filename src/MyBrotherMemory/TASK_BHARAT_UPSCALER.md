# TASK_BHARAT_UPSCALER (BU — BE-4)

> **AIM ref:** [`06_TECH_STACK.md` §9](../../BharatCinemaOSAIM/06_TECH_STACK.md) + [`16_QUALITY_BUDGET_INNOVATION.md` §10.3](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md).

## Why this exists

Today the AIM proposes the "free upscale lane" using Topaz Video AI / Real-ESRGAN — third-party, license-encumbered, non-deterministic across versions. Bharat Upscaler (BU) replaces them with an **IP-sovereign**, **seed-deterministic**, **signed** learned upscaler trained **only on Bharat-rendered footage** so the training data is license-clean by construction.

## Scope

1. `BharatUpscalerWeights` sealed record — model weights + version + `Blake2bHash` + RSA signature. Stored on disk under `src/MyBrotherMemory/weights/bu-vN/`.
2. `BharatUpscaler` pure-static — `Upscale(bpfFrame, targetTier, seed, weights) → bpfFrame`. Same inputs → byte-identical output frame.
3. Training pipeline (offline, separate task target):
   - Source pairs: T720 BPF frame ↔ T4K BPF frame, rendered from the same scene+seed at both tiers via RARG (so the "ground truth" is itself a clean Bharat render, not an internet image).
   - Architecture: ESRGAN-class generator, deterministic forward pass, frozen weights at release.
   - **No data-loaders that touch internet sources at training time.** All training data lives in a signed manifest with per-frame provenance.
4. Inference is CPU + GPU (CUDA optional). Seed-replayable: deterministic CuDNN flags forced, no `nondeterministic_algorithms`.
5. Signed inference cache (CIL contract): key = blake2b256(seed ‖ inputFrameHash ‖ targetTier ‖ weightsHash).

## Definition of Done

- `BharatUpscaler` ships with at least one trained `bu-v0` weights file under Bharat license.
- Inference is deterministic across 1000 reruns: same input → identical output bytes.
- Signed weights manifest verified on load; tampered weights → load refuses.
- A/B benchmark: BU vs Topaz Video AI on a Film#1 fixture frame — SSIM within 0.02; LPIPS within 0.03. Document gap honestly per Law 18.
- Topaz dependency removed from AIM 16 §10.3 once BU is benchmarked at parity ±tolerance.
- `Ns = "VL.upscale.bharat";` echoed in every `Reason`.

## Falsifying gates

- **G-BU1:** Same `(seed, frame, tier, weights)` → byte-identical output across machines.
- **G-BU2:** Tamper any byte in `BharatUpscalerWeights` → load fails with signed refusal.
- **G-BU3:** Training-data manifest signed; every training frame traces to a Bharat scene+seed.
- **G-BU4:** Quality A/B vs Topaz logged in CI artefacts; tolerance gate documented.

## Dependencies

- [TASK_BHARAT_PIXEL_FORMAT.md](./TASK_BHARAT_PIXEL_FORMAT.md) (BPF I/O)
- [TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md](./TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md) (renders training pairs)
- [TASK_PRIVACY_BUDGET_INTEGRATION.md](./TASK_PRIVACY_BUDGET_INTEGRATION.md) (CIL cache + privacy scope)

## Phase

E. Trigger phrase: `brother proceed bharat upscaler`.

## Honesty marker

Until BU ships and benchmarks at parity, the "IP-sovereign upscale lane" is a claim, and AIM 16 §10.3 honestly names Topaz as the interim. Status: **not started**. Training run will be the first paid GPU job after Film#1.
