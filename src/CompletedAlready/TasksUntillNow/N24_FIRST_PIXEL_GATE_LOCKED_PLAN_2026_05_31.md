# N24 — D1 First Pixel-Output Gate of Universal Substrate (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed brother` under
standing ownership mandate `"no compromise for universal cinema os
and no hardcoded"`.
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 8 (Playwright/Live gate), 12, 13 + Vow #8
**Pre-req:** N23 sealed (`7280843`, all 6 universal-substrate seams at N≥3)

---

## Why N24 = D1

Three candidates were routed from N23: D1 (real render), D2
(axis-cell receipt chain), D4 (composer fidelity). I recommended
D1 because every locked claim through N23 is **structural** — the
substrate-universality proof is type-level only. One pixel-output
gate per universal-substrate phase keeps the discipline honest and
gives brother the visceral proof that "no hardcoded" produced
**real cinema**, not just well-shaped C# types.

D2 (receipt chain) raises audit-grade but doesn't change pixel
reality. D4 (rain particles / volumetrics) is fidelity polish for
all three tenants and is meaningful only AFTER one tenant has
rendered once. **D1 first.**

## Tenant choice: T14 sci-fi corridor (newest, third-domain)

- Renders the **just-shipped N23.3 third-domain composer** —
  proves the universal-substrate claim manifests as real pixels
  for the domain that has had zero prior renders in this repo.
- Bharat-pilot (T7) and noir (T9) have been rendered before in
  prior live tests; rendering them here would not be a new fact.
- T14 composer's bpy script is self-contained (no asset GLBs,
  no external materials) — single-process Blender run, no GPU
  required (EEVEE-Next CPU fallback OK).

## Surface area (deliberately minimal)

Lean "single-frame, low-res, gate-skipped-by-default" smoke. No
audio, no ffmpeg, no mux, no signed receipt chain (that's D2). The
question this gate falsifies is precisely one:

> Does `new T14SciFiCorridorBreachSceneComposer().BuildBpyScript(null!)`
> emit a string that, when executed by a real Blender 5.1
> `--background --python`, produces a non-trivial PNG on disk?

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N24.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed @ THIS COMMIT |
| **N24.2** | **D1 single-frame T14 pixel-output gate.** NEW `tests/IntegrationTests/Movie/Live/T14SciFiCorridorBreachRenderLiveTests.cs`. Namespace contains `.Live.` → filtered out by `FullyQualifiedName!~Live`. Silent-skip when `RUN_REAL_RENDER != "1"`. Hard-fails when `RUN_REAL_RENDER=1` but `BCP_BLENDER_EXE` is missing/invalid. Builds the T14 composer bpy script via `new T14SciFiCorridorBreachSceneComposer().BuildBpyScript((CinematicMovieReceipt?)null!)`. Writes to `outputs/T14_render_smoke/scene_t14.py`. Spawns Blender `--background --python` with argv tail `frames_dir 1 320 180 1` (1 frame, 320×180, 1 sample). Drains stdout+stderr async BEFORE `WaitForExit` (charter: deadlock memory). Asserts: (a) exactly one `frame_*.png` exists, (b) > 8 KiB, (c) PNG magic bytes `89 50 4E 47 0D 0A 1A 0A`, (d) luma variance > 0 (not all-black/all-white — proves the scene actually composed). | +1 Live IT file | Medium (real subprocess; gated) | 🟢 sealed `599b477` (LIVE PASS 8.0s on Blender 5.1; frame_0001.png 44132 bytes; T14 composer source UNTOUCHED) |
| **N24.3** | Handback `src/MyBrotherMemory/N24_HANDBACK_2026_05_31.md`. State first-pixel verdict (real PNG bytes hash + render duration). Update plan rows + P_CLEAN. Route D2/D4/D6 + any rendering issues uncovered. | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done

1. D1 Live IT compiles 0E.
2. With `RUN_REAL_RENDER=1` + `BCP_BLENDER_EXE` set on a
   Blender-equipped box, the test produces a real PNG that
   passes all four assertions.
3. Without the env-gate, the test silent-skips (no false-green,
   no false-red).
4. Baseline SD+IT counts unchanged when filter excludes `Live`
   (this is the whole point of `.Live.` namespace placement).
5. Bootstrap registries source UNTOUCHED.
6. Substrate interfaces UNTOUCHED.
7. T14 composer source UNTOUCHED (proves the N23.3 composer
   was already render-correct; if it isn't, that's a substrate
   defect, not a test polish — escalate before patching).

## Inviolable rules respected

- Rule #1 (lock first), Rule #8 (Live/gate at every phase),
  Rule #12 (truthful verdict including honest "didn't render" if
  brother's box can't), Rule #13 (audit-before-draft — checked
  existing `CinematicLiveMovieRunnerLiveTests.cs` + `BlenderRunner`
  patterns before drafting).
- Vow #8: chose smallest-possible-pixel-gate over full pipeline
  rebuild. The full pipeline already exists at
  `CinematicLiveMovieRunner.Render(...)`; D1's purpose is to
  isolate THE COMPOSER as the renderable unit so a failure here
  cannot be blamed on ffmpeg / audio / receipt chain.

## What N24 does NOT do

- Does NOT wire T14 into the full `CinematicLiveMovieRunner`
  audio+mux pipeline (deferred; T7-locked axis assertions would
  block it without a substrate edit).
- Does NOT cryptographically sign the rendered PNG (that's D2).
- Does NOT bump fidelity — same composer source as N23.3 (D4).
- Does NOT alter the `Live` filter or CI execution policy.
- Does NOT render T8/T9 (Bharat + noir already proven elsewhere;
  this gate is for the brand-new third-domain tenant).
