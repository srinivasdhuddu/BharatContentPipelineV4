# N25 — D2 Axis-Cell Receipt Chain on Rendered PNG (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed brother` under
standing ownership mandate `"no compromise for universal cinema os
and no hardcoded"`.
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 9 (signed artefacts), 12, 13 + Vow #8
**Pre-req:** N24 sealed (`d3d55fa`, D1 first-pixel gate green for T14)

---

## Why N25 = D2 (architect recommendation accepted by default)

After N24's first-pixel verdict, the rendered PNG is bytes-on-disk
with no provenance. The substrate cannot answer:

> "Did the bytes in `frame_0001.png` come from the T14 axis-cell
> (T14-scifi-corridor-breach / N14-neutral-corridor-english /
> F1-full-3d-runtime-cinema), executed at fixed UTC, by composer
> id `t14-scifi-corridor-breach`?"

D2 closes this: a signed `RenderedFrameReceipt` binds the PNG hash
to the axis-cell triple + composer id + fixed UTC, signed with the
charter RSA fixture (D=2753, E=17, N=3233). Every future render
ships with a verifiable provenance record.

## Surface area

ONE pure-static signer + ONE receipt record + ONE contract test
suite. The signer is universal substrate (works for any tenant's
axis-cell), not T14-specific. Mirrors `YouTubeMasterSigner` exactly
in structure (canonicalize → Blake2b-256 → RSA fixture sign/verify).

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N25.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed @ THIS COMMIT |
| **N25.2** | **D2 RenderedFrameReceipt + signer.** NEW `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedFrameReceipt.cs` (sealed record positional ctor: `StoryAxisTag`, `NativityAxisTag`, `FormatAxisTag`, `ComposerId`, `FrameRelPath`, `FrameBytes` (long), `FrameHashBlake2bHex`, `WidthPx`, `HeightPx`, `Samples`, `RenderedAtUtc` (DateTimeOffset, fixed-UTC `2026-05-04T12:00:00Z` for fixtures), `ContentHashHex`, `SignatureHex`). NEW `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedFrameSigner.cs` (static; `CanonicalBytes` joins fields `v1|story|nativity|format|composerId|relPath|bytes|frameHash|w|h|samples|renderedAtUtc:O`; `Sign(AxisCell axisCell, ISceneComposer composer, string frameRelPath, byte[] framePngBytes, int width, int height, int samples, DateTimeOffset renderedAtUtc, BigInteger d, BigInteger n)`; `SignWithFixture` overload; `Verify(receipt, e, n)`; `VerifyWithFixture`. Hash domain: Blake2b-256 over canonical UTF8 bytes; RSA-textbook fixture D=2753 E=17 N=3233 mirroring `YouTubeMasterSigner`). NEW 5-6 contract tests in `tests/StackDiscipline/RenderedFrameSignerContractTests.cs`: (a) signer canonical-bytes is byte-stable for fixed inputs, (b) sign-then-verify round-trip with fixture, (c) verify fails on PNG hash tamper, (d) verify fails on axis-cell tamper, (e) verify fails on composer-id tamper, (f) seam-purity: signer source contains zero pilot tokens (works for any tenant). Substrate UNTOUCHED. | +2 src + 1 SD test file | Low | 🟢 sealed `91e242e` (SD 2282→2289 +7 exact; +1 over plan's 5-6 upper bound because the bonus VerifyFrameBytes fact was already named in the plan body) |
| **N25.3** | **D2 T14 live receipt-chain proof.** EXTEND `tests/IntegrationTests/Movie/Live/T14SciFiCorridorBreachRenderLiveTests.cs` with a SECOND fact `T14_Real_Render_Produces_Signed_AxisCell_Bound_Receipt` (same Live gate). After the existing 4 PNG assertions: build `SciFiCorridorAxisCell.Value` triple, sign a `RenderedFrameReceipt` over the real PNG bytes + composer + axis-cell + fixed UTC. Write receipt JSON to `outputs/T14_render_smoke/receipt_t14.json`. Assertions: (g) receipt verifies under fixture, (h) receipt's StoryAxisTag == "T14-scifi-corridor-breach", (i) receipt's FrameHashBlake2bHex == Blake2b(framePngBytes), (j) tampering one byte of the PNG and re-verifying fails. | +1 fact in existing Live IT | Medium (real subprocess; gated) | 🟢 sealed `0703947` (BOTH facts LIVE PASS in 14.0s; receipt_t14.json signed under fixture; receipt persisted under outputs/T14_render_receipt/) |
| **N25.4** | Handback `src/MyBrotherMemory/N25_HANDBACK_2026_05_31.md`. Cumulative substrate-provenance state. Update plan rows + P_CLEAN. Route D4 + D6 + D7 (if any new gaps surfaced) to N26. | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done

1. Build 0E held.
2. SD ↑ by exactly 5-6 (the new signer contract tests).
3. IT 8226 unchanged under standard filter (`.Live.` test still
   silent-skipped without env opt-in).
4. With `RUN_REAL_RENDER=1` + `BCP_BLENDER_EXE`, the T14 Live IT
   produces both `frame_0001.png` AND `receipt_t14.json`, and
   verifies the receipt round-trip + tamper-rejects.
5. Receipt signer is universal substrate (zero pilot tokens; works
   for any AxisCell + ISceneComposer pair).
6. T14 composer source UNTOUCHED.
7. Bootstrap registries source UNTOUCHED.
8. Substrate interfaces UNTOUCHED (apart from the new receipt
   record + signer, which are pure additions — no interface edits).

## Inviolable rules respected

- Rule #1 (lock first), Rule #6 (sealed record positional ctor),
  Rule #9 (canonical → Blake2b-256 → RSA textbook with charter
  triple), Rule #12 (truthful: ack that tamper-tests are
  byte-mutation tamper tests, not cryptographic-attack proofs),
  Rule #13 (audit-before-draft: mirrored `YouTubeMasterSigner`
  pattern verbatim rather than inventing a parallel hash format).
- Vow #8: chose receipt-chain over fidelity because every
  rendered byte without provenance is a credibility debt that
  compounds; locking D2 first means every future render benefits.

## What N25 does NOT do

- Does NOT add multi-frame receipt aggregation (single-frame
  binding only; multi-frame is D5-future).
- Does NOT replace `CinematicLiveMovieReceipt` (that's the
  full-pipeline mp4 receipt; this is the per-frame composer-output
  receipt — sibling, not replacement).
- Does NOT touch composer source or substrate interfaces.
- Does NOT bump T14 fidelity (D4 remains routed to N26).
- Does NOT register the new signer in DI (override-only call
  pattern, mirroring the rest of the universal-substrate seams).
