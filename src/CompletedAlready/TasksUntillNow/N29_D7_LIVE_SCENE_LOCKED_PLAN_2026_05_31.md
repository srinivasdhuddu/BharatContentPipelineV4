# N29 — D7-Live Real-Blender Scene-Receipt Closure (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** third `proceed brother`
(`"yes proceed brother"`) in same delegation window under standing
mandate `"no compromise for universal cinema os and no hardcoded"`.
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 8 (CLOSES the N28.1 declared deviation),
9, 12, 13 + Vow #8
**Pre-req:** N28 sealed (`bf72ead`, D7-new substrate closed)

---

## Why N29 = D7-Live (pays forward the declared N28 debt)

The N28.1 plan made a **declared** rule #8 deviation: no Live gate
for `RenderedSceneSigner` that phase. I paid that debt forward as
**D7-Live** on the routed list and wrote in N28.3:

> "If a future tenant produces multi-shot scenes, N29+ MUST add a
>  real-Blender multi-shot Live IT exercising RenderedSceneSigner
>  end-to-end."

Under a third proceed-trigger in the same window, **closing a
declared deviation is the highest-honesty move on the list**:

- D4 still blocked by three written promises (no scope yet).
- D6 / D8-new are non-substrate polish.
- D7-Live is *substrate-debt closure*. Under standing mandate
  ("no compromise"), unpaid declared debt is the loudest
  compromise on the board.

The N28.3 note said D7-Live "only opens once a tenant has
multi-shot scene rendering". I can synthesise that condition
**at test time** without inventing orchestration runtime: drive
two separate Blender invocations of T9 with different
`total_frames` per invocation, sign each as a `RenderedShotReceipt`,
aggregate into one `RenderedSceneReceipt`. Two real shots, two
real Blender renders, one real signed scene — zero new
orchestration code, zero substrate edits.

## Surface area

ADDITIVE ONLY. Zero edits to existing substrate / signer / composer
/ axis-cell / receipt sources at any level (frame, shot, scene).

NEW Live IT:
- `tests/IntegrationTests/Movie/Live/T9TwoShotSceneReceiptLiveTests.cs`
  — single `[Fact]` `T9_Two_Shot_Scene_Aggregates_And_Verifies`.
  Drives `RunBlender` twice against the T9 composer's bpy script:
  - Shot A: `total_frames=2` → renders 2 frames → signs each →
    aggregates to `RenderedShotReceipt`.
  - Shot B: `total_frames=3` → renders 3 frames → signs each →
    aggregates to `RenderedShotReceipt`.
  - Then signs both into a single `RenderedSceneReceipt`.

  Asserts:
  - Both shots produce materially distinct `ContentHashHex`
    (the FrameCount field alone differs in canonical bytes, so
    this is structurally guaranteed; asserted at runtime anyway).
  - Scene receipt verifies under fixture.
  - `VerifyShots(scene, [shotA, shotB])` returns true.
  - Reorder attack (swap to `[shotB, shotA]`) rejected.
  - Drop attack (present only `[shotA]`) rejected.

Persists `outputs/T9_scene_receipt/{shotA/frames,shotB/frames,
receipt_shotA.json,receipt_shotB.json,receipt_scene.json}`.

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N29.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed `eed0595` |
| **N29.2** | NEW `T9TwoShotSceneReceiptLiveTests` (1 Fact, gated). | +1 IT | Medium (TWO real Blender invocations; gated) | 🟢 sealed `975b477` (Live PASS 7.4s) |
| **N29.3** | Handback `src/MyBrotherMemory/N29_HANDBACK_2026_05_31.md`. State scene artifact + closes D7-Live debt. Update plan rows + P_CLEAN. Route D4 + D6 + D8-new to N30. | +1 doc | Low | 🟢 sealed _this commit_ |

## Definition of Done

1. Build 0E held.
2. SD 2305 unchanged (no new SD this phase).
3. IT 8226 unchanged under standard filter (`.Live.` test
   silent-skipped without env opt-in).
4. With `RUN_REAL_RENDER=1` + `BCP_BLENDER_EXE`, the T9 Live IT
   produces 2+3=5 real PNG frames + 2 shot receipts + 1 scene
   receipt that verifies under the charter fixture.
5. Reorder attack rejected.
6. Drop attack rejected.
7. `RenderedFrameReceipt` / `RenderedFrameSigner` source:
   **UNTOUCHED** since `91e242e`.
8. `RenderedShotReceipt` / `RenderedShotSigner` source:
   **UNTOUCHED** since `6c8639a`.
9. `RenderedSceneReceipt` / `RenderedSceneSigner` source:
   **UNTOUCHED** since `6ee505f`.
10. All composer / axis-cell / bootstrap sources: **UNTOUCHED**.
11. **D7-Live routed item — CLOSED**. N28.1 declared deviation
    fully paid forward.

## Inviolable rules respected

- Rule #1 (lock-first): N29.1 plan committed before any code.
- Rule #8 (Live gate every phase): N29.2 ships a Live IT with
  the charter `dotnet-process-pipe-deadlock` drain pattern,
  AND retroactively satisfies the N28 declared deviation.
- Rule #9 (signed artefacts): exercises N28 signer under
  charter fixture against real Blender output.
- Rule #12 (truthful verdict): the D7-Live debt named in N28.1
  is now closed in N29.3, not silently forgotten.
- Rule #13 (audit-before-draft): verified `RenderedSceneSigner.Sign`
  requires uniform axis+composer (both shots use T9 noir, so
  this is naturally satisfied); verified shot ContentHashHex
  will differ between FrameCount=2 and FrameCount=3 invocations
  because FrameCount is in the canonical bytes (line in
  `RenderedShotSigner.CanonicalBytes`).
- Vow #8 (innovator-architect): under a third proceed-trigger,
  picked declared-debt-closure over polish. Substrate completion
  with debt-receipts is the highest-value substrate-honest move
  available without scope-lock.

## What N29 does NOT do

- Does NOT trigger D4 fidelity (brother scope-lock pending;
  promise count now 4: N26.3 + N27.4 + N28.1 + N29.1).
- Does NOT alter any signer or receipt (a byte change anywhere
  in the three-rung substrate would be a regression).
- Does NOT introduce a multi-shot orchestration runtime in
  production code — only an IT-level driver that exercises
  the substrate by direct sequential Blender invocations.
  Real orchestration belongs in a future Live phase when a
  tenant pipeline requires it.
