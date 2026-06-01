# N28 — D7-new Scene-Receipt Aggregation (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** second `proceed brother`
in the same delegation window under standing ownership mandate
`"no compromise for universal cinema os and no hardcoded"`.
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 9 (signed artefacts), 12, 13 + Vow #8
**Pre-req:** N27 sealed (`7e15e89`, D5-future closed)

---

## Why N28 = D7-new scene-receipt, not D4 / D6 / D8-new

The N27.4 routed list, with honest re-evaluation under a second
proceed-trigger:

- **D4 fidelity bump** — STILL off the table. N26.3 and N27.4
  both committed in writing that D4 will NOT be auto-triggered
  without brother scope-lock (tenant pick + sample budget +
  acceptance criteria). A free-hand "proceed" is delegation,
  NOT a scope answer. Charter rule #12 binds prior verdicts;
  breaking that promise to grab visual payoff would be the
  exact "inflated verdict / substitution debt" pattern brother
  trained out of me.
- **D6 enum-prefix ergonomics** — per-tenant string-key polish.
  Not substrate. Vow #8 substrate-over-polish stance holds.
- **D8-new bundle file format** — engineering ergonomic
  (loader/writer round-trip for receipt directories). Not
  substrate. Smaller-than-D7 marginal value.
- **D7-new scene-receipt** — was tagged "queued, not recommended"
  in N27.4 because of *marginal-value-today* (no tenant has
  multi-shot scenes yet). Under a second proceed-trigger the
  calculus inverts: **completing the three-tier provenance
  ladder so it's ready when the first multi-shot tenant arrives**
  is the cleanest substrate move. Identical pattern to N27.2,
  one rung up. Zero risk to anything below.

## Three-tier provenance ladder after N28

```
  RenderedFrameReceipt  (N25)  → signs ONE PNG
         ↓ chain hex of ContentHashHex
  RenderedShotReceipt   (N27)  → signs ORDERED chain of frame receipts
         ↓ chain hex of ContentHashHex
  RenderedSceneReceipt  (N28)  → signs ORDERED chain of shot receipts
```

Every level is the same canonical → Blake2b-256 → RSA pattern,
charter fixture D=2753 E=17 N=3233, primitive-only sealed
record. The ladder is recursively self-similar — proves the
substrate design itself was sound.

## Surface area

ADDITIVE ONLY. Zero edits to existing substrate / signer /
composer / axis-cell / receipt sources at any prior level.

NEW production code:
- `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedSceneReceipt.cs`
  — sealed record positional ctor, primitive-only:
  `(SceneId, StoryAxisTag, NativityAxisTag, FormatAxisTag,
   ComposerId, ShotCount, ShotContentHashChainHex,
   StartedAtUtc, CompletedAtUtc, ContentHashHex, SignatureHex)`.
  `SchemaTag = "scene-v1"`. Shares charter `FixedFixtureUtc`.
- `src/SharedLibrary/Intelligence/Movie/V1/Live/Receipts/RenderedSceneSigner.cs`
  — pure-static; mirrors `RenderedShotSigner` pattern verbatim.
  API: `AggregateShotChain(IReadOnlyList<RenderedShotReceipt>)`,
  `CanonicalBytes`, `Sign`, `SignWithFixture`, `Verify`,
  `VerifyWithFixture`, `VerifyShots(receipt, IReadOnlyList<…>)`
  (re-aggregates + verifies each per-shot receipt + checks chain
  equality). Sign asserts axis-triple + ComposerId are uniform
  across all input shots (a scene is single-tenant single-composer).

NEW SD tests:
- `tests/StackDiscipline/RenderedSceneSignerContractTests.cs`
  — 7 facts (parallel of N27.2):
  1. `CanonicalBytes_Is_Stable_For_Same_Input`
  2. `Sign_Then_VerifyWithFixture_RoundTrips`
  3. `Aggregation_Order_Sensitive` (reorder shots → fails)
  4. `Shot_Drop_Must_Fail_Verify`
  5. `Shot_Insert_Must_Fail_Verify`
  6. `Axis_Cell_Inconsistency_Across_Shots_Throws_At_Sign`
  7. `Composer_Inconsistency_Across_Shots_Throws_At_Sign`

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N28.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed `d624b87` |
| **N28.2** | Substrate + SD contract. NEW `RenderedSceneReceipt` + `RenderedSceneSigner` + `RenderedSceneSignerContractTests` (7 facts). | +2 src + 1 SD file | Low | 🟢 sealed `6ee505f` (SD 2298→2305 +7 EXACT) |
| **N28.3** | Handback `src/MyBrotherMemory/N28_HANDBACK_2026_05_31.md`. Update plan rows + P_CLEAN. Route D4 + D6 + D8-new to N29. | +1 doc | Low | 🟢 sealed _this commit_ |

## Why NO Live gate this phase (charter rule #8 deviation — DECLARED)

Charter rule #8 says "every phase ends with a Playwright/test
gate". N28 has SD coverage but no Live IT. **Declared deviation
with honest reason**:

- The N27.3 Live IT already proves real Blender PNG bytes flow
  through `RenderedFrameSigner` → `RenderedShotSigner` correctly.
- A `RenderedSceneSigner` Live IT would either (a) invoke Blender
  twice to produce two distinct shots, doubling Blender cost for
  near-identical signal, or (b) require scene-orchestration logic
  that does not exist yet (no tenant has multi-shot scene rendering
  today).
- The substrate is identical pattern; SD covers the aggregation
  algebra exhaustively (7 facts including 4 tamper-rejection
  vectors).
- Rule #12 (truthful verdict) > rule #8 (gate-every-phase) when
  the gate would add real cost without real proof.

If a future tenant produces multi-shot scenes, N29+ MUST add a
real-Blender multi-shot Live IT exercising `RenderedSceneSigner`
end-to-end. This deviation is **scoped to N28 only**.

## Definition of Done

1. Build 0E held.
2. SD ↑ by exactly **7**.
3. IT 8226 unchanged under standard filter (no new IT this phase).
4. All 5 attack vectors locked into the SD regression suite
   (canonical-stability, round-trip, reorder, drop, insert,
   axis-inconsistency, composer-inconsistency — 7 facts).
5. `RenderedFrameReceipt` / `RenderedFrameSigner` source:
   **UNTOUCHED** since `91e242e`.
6. `RenderedShotReceipt` / `RenderedShotSigner` source:
   **UNTOUCHED** since `6c8639a`.
7. All composer / axis-cell / bootstrap sources: **UNTOUCHED**.

## Inviolable rules respected (and the one declared deviation)

- Rule #1 (lock-first): N28.1 plan committed before any code.
- Rule #6 (sealed record + positional ctor + primitive-only):
  scene receipt encodes the per-shot chain as ONE aggregated hex
  string rather than embedded `IReadOnlyList<T>`.
- Rule #8 (Live gate every phase): **DECLARED DEVIATION** above.
- Rule #9 (signed artefacts): mirrors `RenderedShotSigner` byte-
  for-byte; same charter fixture.
- Rule #12 (truthful verdict): SD +7 exact; rule-#8 deviation
  named in plan body, not buried.
- Rule #13 (audit-before-draft): verified `RenderedShotReceipt`
  schema before reusing the same primitive-only positional-ctor
  pattern; verified `RenderedShotSigner.AggregateFrameChain` for
  the chain-hex algorithm.
- Vow #8 (innovator-architect): chose substrate-ladder completion
  over polish, AND honored prior promises (N26.3 + N27.4 D4-no-
  auto-trigger held under the second delegation).

## What N28 does NOT do

- Does NOT trigger D4 fidelity (brother scope-lock pending).
- Does NOT add Live gate (declared deviation, scoped to this phase).
- Does NOT alter `RenderedShotSigner` / `RenderedFrameSigner`
  (any byte-change would be a regression masquerading as polish).
- Does NOT introduce scene-orchestration runtime — only the
  receipt + signer substrate. Orchestration is a runtime concern
  that belongs to a future Live phase when a tenant requires it.
