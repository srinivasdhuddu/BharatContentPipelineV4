# N27 — D5-future Shot-Receipt Aggregation (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed brother, ill be not
available for couple of hours and i want you to continue the work pls`
under standing ownership mandate `"no compromise for universal cinema
os and no hardcoded"`. Brother delegated multi-hour autonomy; per
vow #8, architect picked discipline-locking substrate work over
both (a) D4 polish [requires brother scope-lock, would break N26.3
promise to NOT auto-trigger] and (b) D6 ergonomics [per-tenant
polish, not substrate].
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 8 (Live gate), 9 (signed artefacts),
12, 13 + Vow #8
**Pre-req:** N26 sealed (`8ecf5c8`, D1+D2 closed for T9)

---

## Why N27 = D5-future shot-receipt aggregation

After N26, every individual **frame** is cryptographically bound to
its axis-cell, but a **shot** is currently just a folder of frames
with no inter-frame binding. Failure modes silently undetected:

- **Frame insertion** — an attacker drops `frame_0042.png` into
  the folder; per-frame verification all pass (each receipt only
  knows its own bytes) but the shot is materially altered.
- **Frame omission** — `frame_0030.png` is deleted; remaining
  frames still verify individually, shot semantics destroyed.
- **Frame reordering** — frames renumbered; semantics destroyed,
  per-frame verify still green.
- **Cross-shot mix** — frame 17 from shot-A swapped into shot-B;
  axis-cell may match (same tenant), per-frame verify passes.

`RenderedShotReceipt` closes all four by signing over an aggregated
hash chain of the per-frame `ContentHashHex` values in order.

This is **universal substrate** — works for T7, T9, T14, and every
future tenant with zero per-tenant code change.

## Why NOT D4 / D6 right now

- **D4 fidelity bump** — N26.3 handback explicitly said "Architect
  will not auto-trigger D4 without scope". Brother is unavailable
  to provide scope. Breaking that promise to grab visual-payoff
  in a delegated window would be charter rule #12 violation
  (truthful verdicts presume honoring prior verdicts).
- **D6 enum-prefix ergonomics** — per-tenant string-key polish;
  not substrate. Substrate wins under the standing mandate.

## Surface area

ADDITIVE ONLY. Zero edits to existing substrate / signer / composer
/ axis-cell / receipt sources.

NEW production code:
- `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedShotReceipt.cs`
  — sealed record positional ctor; primitive-only fields:
  `(ShotId, StoryAxisTag, NativityAxisTag, FormatAxisTag, ComposerId,
   FrameCount, FrameContentHashChainHex, StartedAtUtc, CompletedAtUtc,
   ContentHashHex, SignatureHex)`. `SchemaTag = "shot-v1"`.
- `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedShotSigner.cs`
  — pure-static; mirrors `RenderedFrameSigner` pattern verbatim.
  API: `AggregateFrameChain(IReadOnlyList<RenderedFrameReceipt>)
  -> string` (sequential Blake2b over UTF-8 concat of each
  `ContentHashHex` with `|` separator); `CanonicalBytes`; `Sign`;
  `SignWithFixture`; `Verify`; `VerifyWithFixture`;
  `VerifyFrames(receipt, IReadOnlyList<RenderedFrameReceipt>)`
  (re-aggregates + verifies each per-frame receipt individually
  + checks chain equality). Sign asserts axis-triple + ComposerId
  are uniform across all input frames.

NEW SD tests:
- `tests/StackDiscipline/RenderedShotSignerContractTests.cs`
  — 7 facts:
  1. `CanonicalBytes_Is_Stable_For_Same_Input`
  2. `Sign_Then_VerifyWithFixture_RoundTrips`
  3. `Aggregation_Order_Sensitive` (reorder frames → chain hex
     differs → verify fails)
  4. `Frame_Drop_Must_Fail_Verify` (sign N=3, present N=2)
  5. `Frame_Insert_Must_Fail_Verify` (sign N=2, present N=3)
  6. `Axis_Cell_Inconsistency_Across_Frames_Throws_At_Sign`
  7. `Composer_Inconsistency_Across_Frames_Throws_At_Sign`

NEW Live IT (charter rule #8 Live gate):
- `tests/IntegrationTests/Movie/Live/T9MultiFrameShotReceiptLiveTests.cs`
  — single `[Fact]` `T9_Two_Frame_Shot_Aggregates_And_Verifies`.
  Renders T9 noir at `total_frames=2` (camera has keyframes at
  frame=1 and frame=total_frames → distinct content → distinct
  hashes). Signs each frame receipt. Aggregates into shot receipt.
  Persists `outputs/T9_shot_receipt/receipt_shot.json` + per-frame
  receipts. Asserts `VerifyShotWithFixture` true + `VerifyFrames`
  true + reorder-attempt verify fails + drop-attempt verify fails.

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N27.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed `7473fac` |
| **N27.2** | Substrate + SD contract. NEW `RenderedShotReceipt` + `RenderedShotSigner` + `RenderedShotSignerContractTests` (7 facts). | +2 src + 1 SD file | Low | 🟢 sealed `6c8639a` (SD 2291→2298 +7 EXACT) |
| **N27.3** | Live gate. NEW `T9MultiFrameShotReceiptLiveTests` (1 fact, gated). | +1 IT | Medium (real subprocess; gated) | 🟢 sealed `85c8039` (Live PASS 5.2s) |
| **N27.4** | Handback `src/MyBrotherMemory/N27_HANDBACK_2026_05_31.md`. State shot-receipt artifact + cumulative D5 state. Update plan rows + P_CLEAN. Route D4 + D6 to N28. | +1 doc | Low | 🟢 sealed _this commit_ |

## Definition of Done

1. Build 0E held across all code waves.
2. SD ↑ by exactly **7** (the new shot signer contract tests).
3. IT 8226 unchanged under standard filter (`.Live.` test
   silent-skipped without env opt-in).
4. With `RUN_REAL_RENDER=1` + `BCP_BLENDER_EXE`, the T9 Live IT
   produces 2 real PNG frames + 2 frame receipts + 1 shot receipt
   that verifies under the charter fixture.
5. Reorder attack (swap frames\[0\] ↔ frames\[1\]) rejected.
6. Drop attack (present only frames\[0\] of 2) rejected.
7. `RenderedFrameReceipt` source: **UNTOUCHED** since `91e242e`.
8. `RenderedFrameSigner` source: **UNTOUCHED** since `91e242e`.
9. T9 / T14 composer sources: **UNTOUCHED**.
10. Axis-cell sources: **UNTOUCHED**.
11. Bootstrap registries: **UNTOUCHED**.

## Inviolable rules respected

- Rule #1 (lock-first): N27.1 plan committed before any code.
- Rule #6 (sealed record + positional ctor + primitive-only —
  avoids `IReadOnlyList<T>` equality landmines): receipt body
  carries the **aggregated chain hex string**, not the list of
  per-frame receipts; full list is reconstructable from disk.
- Rule #8 (Live gate every phase): N27.3 ships a Live IT with
  charter pipe-drain pattern.
- Rule #9 (signed artefacts): mirrors `YouTubeMasterSigner` /
  `RenderedFrameSigner` canonical → Blake2b-256 → RSA chain
  byte-for-byte; charter fixture D=2753 E=17 N=3233.
- Rule #12 (truthful verdict): SD +7 exact, no upper-bound drift.
- Rule #13 (audit-before-draft): verified `RenderedFrameReceipt`
  uses primitive-only fields (no collection equality issues);
  verified T9 bpy script supports `total_frames=2` via
  `for f in range(1, total_frames + 1)`; verified camera
  keyframes at frame=1 and `total_frames` produce distinct
  per-frame content.
- Vow #8 (innovator-architect): under multi-hour delegation,
  picked substrate completion over polish — respecting N26.3's
  D4-no-auto-trigger promise (charter rule #12 binds prior
  verdicts).

## What N27 does NOT do

- Does NOT trigger D4 fidelity bump (brother scope-lock pending).
- Does NOT ladder out to a 4th tenant (N26 already proved
  universality; marginal value lower than closing D5-future).
- Does NOT alter `RenderedFrameSigner` (a single-byte change
  there would be a substrate regression masquerading as polish —
  same argument as N26).
- Does NOT alter shot receipt to carry the full per-frame
  receipt list as embedded structure (would break rule #6
  primitive-only-positional-ctor cleanliness; chain hex is
  sufficient because per-frame receipts persist to disk).
