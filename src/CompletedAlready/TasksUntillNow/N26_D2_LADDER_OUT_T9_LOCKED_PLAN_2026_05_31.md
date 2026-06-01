# N26 — D1+D2 Ladder-Out to T9 Noir (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed brother` under
standing ownership mandate `"no compromise for universal cinema os
and no hardcoded"`. Brother delegated choice to architect; per
vow #8, architect chose discipline-locking ladder-out over
open-ended fidelity polish.
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 8 (Live gate), 9 (signed artefacts),
12, 13 + Vow #8
**Pre-req:** N25 sealed (`a537a97`, D2 closed for T14)

---

## Why N26 = D2 ladder-out to T9, not D4

After N25, the substrate has rendered + receipt-signed exactly
ONE tenant: T14 sci-fi. The credibility question this leaves open is:

> "Did D1/D2 work because the substrate is universal — or because
> the substrate accidentally fits only T14?"

A second tenant rendering + receipt-signing answers this directly.
T9 noir is the right choice:

- T9 is the established **second non-Hindu domain** (proven across
  6 universal-substrate seams in N20–N23 at tenancy positions).
- `NoirUrbanAxisCell.Value` already exists with stable triple
  `(T9-detective-rain-alley, N9-neutral-urban-english, F1-full-3d-runtime-cinema)`.
- `T9DetectiveRainAlleySceneComposer` already exists with the
  identical argv tail (`frames_dir total_frames width height samples`)
  T14 uses.
- Zero new substrate / composer / bootstrap edits required.

D4 (fidelity bump) remains routed forward — it needs brother's
scope-lock first (which tenant? sample budget? acceptance criteria?)
or it becomes infinite polish. I will NOT trigger D4 without
explicit operator scope.

## Surface area

Mirror the T14 Live IT structure on T9. ONE new Live IT file with
TWO `[Fact]` methods (pixel-gate + receipt-chain), gated identically
(namespace `.Live.`, `RUN_REAL_RENDER=1`, `BCP_BLENDER_EXE`).
Persists `outputs/T9_render_smoke/` + `outputs/T9_render_receipt/`.

Plus ONE SD universality contract test asserting `RenderedFrameSigner`
round-trips with the T9 noir axis-cell + composer pair — locks the
substrate-universality claim into the regression suite without
needing Blender (the SD test uses synthetic PNG bytes).

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N26.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed @ THIS COMMIT |
| **N26.2** | **D2 universality SD fact + T9 Live IT.** NEW `tests/StackDiscipline/RenderedFrameSignerNoirUniversalityContractTests.cs` (2 facts: T9 round-trip + cross-tenant T14->T9 tamper rejection). NEW `tests/IntegrationTests/Movie/Live/T9DetectiveRainAlleyRenderLiveTests.cs` (mirror T14: 2 facts pixel-gate + receipt-chain). VERIFIED: SD 2289->2291 (+2 EXACT), BOTH Live PASS in 7.0s, T9 PNG SHA256 3C6448F9..., signature 714. | +1 SD test + 1 Live IT | Medium (real subprocess; gated) | 🟢 sealed `7a9ffa1` |
| **N26.3** | Handback `src/MyBrotherMemory/N26_HANDBACK_2026_05_31.md`. Cumulative substrate state. State T9 first-pixel + receipt verdict. Update plan rows + P_CLEAN. Route D4 + D6 + D5-future to N27. | +1 doc | Low | 🟢 sealed _this commit_ |

## Definition of Done

1. Build 0E held.
2. SD ↑ by exactly 2 (the new universality contract tests).
3. IT 8226 unchanged under standard filter (`.Live.` test still
   silent-skipped without env opt-in).
4. With `RUN_REAL_RENDER=1` + `BCP_BLENDER_EXE`, the T9 Live IT
   produces real PNG bytes AND a verifying `receipt_t9.json`.
5. Cross-tenant tamper test (T14 receipt → swap to T9 → verify
   fails) proves receipts are domain-bound, not domain-fungible.
6. T14 composer source UNTOUCHED.
7. T9 composer source UNTOUCHED.
8. Substrate interfaces UNTOUCHED.
9. `RenderedFrameSigner` source UNTOUCHED (proves N25's signer
   was already universal — no patch needed for a second tenant).
10. Bootstrap registries source UNTOUCHED.

## Inviolable rules respected

- Rule #1 (lock-first): N26.1 plan committed before any code.
- Rule #8 (Live gate every phase): N26.2 includes a Live IT
  with charter pipe-drain pattern.
- Rule #9 (signed artefacts): receipts via charter fixture.
- Rule #12 (truthful verdict): SD ↑ exactly 2, no upper-bound
  drift this time.
- Rule #13 (audit-before-draft): confirmed `NoirUrbanAxisCell.Value`
  + `T9DetectiveRainAlleySceneComposer` exist and use identical
  argv tail before drafting.
- Vow #8 (innovator-architect): chose discipline-lock (D2
  ladder-out) over visual-polish (D4) when brother gave free
  hand, because every-tenant-provenance is a substrate
  guarantee while polish is per-tenant content debt.

## What N26 does NOT do

- Does NOT bump fidelity for any tenant (D4 → N27, scope-lock
  required first).
- Does NOT ladder out to T7 / T8 (T7 bootstrap axis is locked-
  in-fixtures, no public `AxisCell` cell class; T8 fisherman
  storm composer was a half-tier composer without a dedicated
  axis-cell class. Proving D2 for T9 is the credible-minimal
  ladder-out; further tenants are queueable but lower-marginal).
- Does NOT alter the `Live` filter or CI execution policy.
- Does NOT touch `RenderedFrameSigner` (a single-byte change
  there would be a substrate regression masquerading as polish —
  N25 proved it was already universal).
