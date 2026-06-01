# TASK — Phase POC · 30-Second Real Watchable Render (empirical floor before Film#1)

| Field | Value |
|---|---|
| Source | Brother's standing critique 2026-05-23 night: *"First atleast if your os is done with implementation and rest we can try for POC which i already planned with tests folder then once you proven and confident the if you can plan for this kind of 30 mins video makes sense or not"* |
| Where | New: `tests/IntegrationTests/RenderDispatch/Live/PhasePoc30sLiveTests.cs`. Reuses Half-A only. Extends existing [PhaseDRealBlenderE2ELiveTests](../../tests/IntegrationTests/RenderDispatch/Live/PhaseDRealBlenderE2ELiveTests.cs) seam. |
| Phase | **POC** — runs AFTER Phase U (no Krishna hardcode allowed in the proof) and BEFORE Phase M sub-step M2 |
| % complete | **0 %** (Phase A 1-PNG smoke exists; multi-second video does not) |
| Verdict | **NOT STARTED** — zero seconds of real watchable output ship today |

## Problem statement

The signed `FilmIdentityReceipt` shipped in [V6k](./CurrentlyWorking.md) pins Film#1 at:
- T720 cloud render
- ~₹7,500 cost ceiling
- 30-minute runtime

**None of those numbers have any empirical basis.** They were transcribed from [15_FILM_ONE_LOCK.md](../../BharatCinemaOSAIM/15_FILM_ONE_LOCK.md) which itself was authored before any real render had happened on this engine. Committing them cryptographically without proof violates Law-18 (Truthful Verdicts).

**The smallest honest empirical slice** that lets us validate (or falsify) the Film#1 economics is a **30-second real watchable video** containing all 5 bound innovations:
- I1 — real scene composition (1 character + 1 environment + cinematic camera at 1920×1080)
- I2 — rigged biped + one walk-cycle (≥ 24 frames) + one spoken line with phoneme-driven lipsync
- I3 — adaptive BGM bound to ENS-derived beats for the 30-second window
- I4 — at least 1 world-reactivity handle (wind OR fog OR light-tilt) firing in response to ENS
- I5 — IdentityHash byte-identical across the 30-second clip's keyframes

## Inviolable rules (Vow-8 honesty)

- No placeholder PNG. Output is a real `.mp4` (or `.webm`) on disk, ≥ 30 seconds, ≥ 720p, with audio track.
- No FirstMovie-quarantined code in the call path. Phase U registries only.
- No SaaS music. BGM via D5.1..D5.4 kernel chain (`BseScoreOrchestrator` → real mix).
- No fake-fallback. If Blender is absent, the test honest-skips; it does NOT produce a placeholder and pretend.
- Brother's eyes are the final UAT. Test green is necessary but not sufficient.

## Acceptance criteria

1. **30-second clip on disk** — `outputs/poc-30s/poc.mp4`, ≥ 30 sec, 1920×1080 @ 24 fps, H.264 + AAC.
2. **End-to-end signed receipt** — `Poc30sReceipt` (sealed record) cross-binds:
   - PerformancePlan hash (from UPC convergence ladder)
   - PNG frame bundle hash (Blender output)
   - WAV BGM hash (from `BseScoreMix`)
   - WAV voice hash (from VoiceService)
   - Final mp4 hash
   - All hashes Blake2b-256, receipt signed under charter triple
3. **Innovation witnesses** — receipt carries 5 boolean axes I1..I5, each `true` only if the corresponding gate passes:
   - I1: ≥ 720 unique frames present, each ≥ 1 KB, PNG magic verified
   - I2: bone-transform delta between frame 0 and frame 240 ≥ epsilon for ≥ 8 bones; viseme channel changes ≥ 6 times over the spoken line
   - I3: BGM WAV non-silent (energy > threshold); BGM hash differs across 3 ENS perturbations (deterministic adaptiveness)
   - I4: at least 1 world-reactivity axis (e.g. wind speed) varies > epsilon across the clip
   - I5: IdentityHash sampled at frames {0, 240, 480, 720} byte-identical
4. **Cost telemetry** — receipt records render wallclock, GPU-seconds, peak VRAM. This is the empirical foundation Film#1's ₹7,500 claim either survives or collapses against.
5. **Lock gate `PhasePoc30sLockGate`** — deterministic contract pins (8+ tests, env `RUN_PHASE_POC_LOCK=1`): receipt schema + Ns + 5-innovation axes + tamper-refusal.
6. **Live gate `PhasePoc30sLiveTests`** — real render (2 tests, env `RUN_REAL_BLENDER=1 + RUN_PHASE_POC_E2E=1`): produces the mp4 + asserts every claim. Honest-skip when env unset.
7. **Brother's UAT step** — after Live green, brother watches the 30 seconds. If brother nods: POC accepted. If not: receipt amended with `BrotherVerdict = NotAccepted` + reason. **No advance to Phase M M2 without `BrotherVerdict = Accepted`.**

## Gate

- Charter test suite green.
- `PhasePoc30sLockGate` 8+/0/0 green.
- `PhasePoc30sLiveTests` green on a Blender+ffmpeg-equipped host (brother's own machine).
- `outputs/poc-30s/poc.mp4` exists, watchable, brother-approved.

## What this PROVES (and what it does NOT)

- ✅ Proves: the substrate end-to-end actually emits a watchable video.
- ✅ Proves: lipsync/rig/BGM/reactivity layers compose without fakes.
- ✅ Provides empirical cost data for re-evaluating Film#1's ₹7,500 / 30-min targets.
- ❌ Does NOT prove: 30-minute runtime feasibility (linear extrapolation is allowed only AS A HYPOTHESIS; actual proof requires Film#1 itself).
- ❌ Does NOT prove: cinematic quality. That is brother's eye, not a test.

## After POC green: what happens to Film#1

- If POC proves the rough cost model holds: `FilmIdentityReceipt`'s `IsProvisional` flag flips to `false`; Phase M M2 starts.
- If POC reveals the cost model is wrong (e.g. 30 sec costs ₹250 → 30 min = ₹15,000, double the ceiling): `FilmIdentityReceipt` is **re-signed** with revised numbers BEFORE M2. The earlier provisional receipt is preserved (Law-15) for audit.
- If POC reveals quality is unacceptable: pause Phase M; brother decides whether to deepen Phase C/D runtime engines first.

## Phase ordering

POC is the **only** legitimate path from Phase U → Phase M. No Phase M sub-step beyond M1 starts until POC is green + brother-approved.
