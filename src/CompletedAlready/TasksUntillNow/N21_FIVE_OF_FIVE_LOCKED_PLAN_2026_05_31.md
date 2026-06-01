# N21 — Five-of-Five Phase-U Seams to N=2 (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed pls` (against the standing
ownership mandate `"you are now owner so requesting you for no compromise for
universal cinema os"` 2026-05-30, reinforced by `"no compromise for universal
cinema os and no hardcoded being an architect and innovator"` mid-N20)
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 12, 13 + Vow #8
**Pre-req:** N20 sealed (`952e33b`, 3 of 5 Phase-U seams at N=2)

---

## Why this exists (gap closed)

N20 brought `INicheRegistry`/U.4 to N=2 alongside the two story-bound
seams already proven in N19. Two Phase-U seams remain at N=1:

- **`AxisCell`/U.2** — only one operator-supplied axis-cell triple
  has ever flowed through `OneVideoLaunchGate.Authorise`.
- **`IStyleProfileRegistry` / `AddBharatStyleSeams`/U.5** — only
  `BharatBootstrapStyleProfileRegistry` ships as a real impl.
  (`NullStyleProfileRegistry` exists in the `StyleSeamContractTests`
  fixture but is a degenerate counter-example, not a true second
  tenant — vow-#12 honest call.)

N21 brings both to N=2 with **non-Hindu non-Indian-rooted** tenants
(matching N20's NoirUrban universe), then proves all five seams
simultaneously with one five-seam end-to-end fact.

## D7 distribution-policy decision (closed by architect)

Brother queued D7 (whether `NoirUrbanNicheRegistry` should move out
of `Roster/V1/`). Architect call per Vow #8 — **keep it in
`Roster/V1/`** because:
- It is a reference *second tenant* used by the universality tests,
  not a default DI binding.
- `RosterServiceCollectionExtensions.AddBharatRosterSeams()` does
  not register it; tenants opt in by composing it explicitly.
- Moving it would force a duplicate of the inline namespace
  comments + manual analyzer allow-path edit. Net cost > value.
N21 adopts the same convention: noir-urban second tenants for U.2
and U.5 also live next to their seam interfaces, never wired in
the bootstrap DI extension. **D7 — CLOSED.**

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N21.1** | Lock this plan. Commit only — no code. | This file | Low | 🟢 sealed `955c793` |
| **N21.2** | **U.5 second tenant (concrete, not degenerate).** NEW `src/StyleService/Services/NoirUrbanStyleProfileRegistry.cs` implementing `IStyleProfileRegistry` with at least one noir-urban `StyleProfilePreset` whose `NicheAffinity` references the string-keyed `"noir-urban"` slug (N20.2 surface). NEW `tests/StackDiscipline/NoirUrbanStyleProfileRegistryContractTests.cs` (+3 tests: pilot-vocab-free / registry-exposes-noir-preset / `AddBharatStyleSeams()` + override registers noir tenant as resolved `IStyleProfileRegistry`). Bootstrap registry source UNTOUCHED. `AddBharatStyleSeams` source UNTOUCHED — override path is the existing last-registration-wins DI semantic. | +1 src tenant, +1 test file | Low | 🟢 sealed `052a974` |
| **N21.3** | **U.2 second tenant.** NEW `src/SharedLibrary/Intelligence/Launch/V1/SampleAxisCells.cs` carrying `public static readonly AxisCell NoirUrbanAxisCell = new("T9-detective-rain-alley", "N9-neutral-urban-english", "F1-full-3d-runtime-cinema")` next to a parallel `BharatBootstrapAxisCell` constant (T7 default). NEW `tests/StackDiscipline/NoirUrbanAxisCellContractTests.cs` (+3 tests: pilot-vocab-free file / record-equality-honoured-across-three-distinct-cells / NoirUrbanAxisCell tags distinct from BharatBootstrapAxisCell tags). `AxisCell.cs` UNTOUCHED. | +1 src tenant, +1 test file | Low | 🟢 sealed `272e623` (delivered as `NoirUrbanAxisCell.cs` rather than `SampleAxisCells.cs` — single-tenant file matches the U.4 noir-tenant pattern; bootstrap triple stays pinned inside the existing receipt fixtures rather than being re-asserted as a parallel constant) |
| **N21.4** | **Five-of-five seam end-to-end proof.** NEW `tests/StackDiscipline/FiveSeamFullStackEndToEndTests.cs` (+1 combined-swap fact) that within ONE try/finally installs `NoirUrbanNicheRegistry` + `NoirUrbanStyleProfileRegistry` + reads `SampleAxisCells.NoirUrbanAxisCell` + swaps `IntelSeedData.Default` to T9 seed + swaps `CinematicLiveMovieRunner.DefaultSceneComposer` to T9 composer; observes all five surfaces simultaneously carry the noir-urban universe; cross-seam consistency check (axis-cell.StoryAxisTag == niche-registry default-story-axis == composer-id-stem == seed identity-family). Restores all swappable seams; non-swappable (axis-cell + style-registry) are read-only by construction. | +1 test file | Low | 🟢 sealed `c2a34f6` |
| **N21.5** | Handback `src/MyBrotherMemory/N21_HANDBACK_2026_05_31.md`. Honest pass/fail/skip, allowlist delta, substrate-untouched assertion (only additive new tenant files), N21 brings all 5 Phase-U seams to N=2. Suggest N22 for D1 (real-render gate behind `RUN_LIVE_ROSTER=1`), N23 for D3-continuation (fourth-story arctic-survival / sci-fi corridor), N24 for D5 (`INativityCharacterRegistry` extraction). Mark plan rows + P_CLEAN sealed. | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done (N21 whole-plan)

1. Two new universal-substrate tenant files
   (`NoirUrbanStyleProfileRegistry.cs`, `SampleAxisCells.cs`) live
   next to their seam interfaces.
2. Three new contract tests (N21.2, N21.3, N21.4) prove the two
   remaining Phase-U seams reach N=2 and that ALL FIVE Phase-U
   seams accept the noir-urban tenancy simultaneously.
3. **Substrate is not edited.** Zero edits to `AxisCell.cs`,
   `INicheRegistry.cs`, `StyleProfileRegistry.cs`,
   `StyleServiceCollectionExtensions.cs`,
   `CinematicLiveMovieRunner.cs`, `IntelSeedData.cs`,
   `Niche.cs`. Pure additive.
4. Build 0E held; SD count grows by exactly +7 (3+3+1); IT baseline
   104F/8110P/5S/8219T held exactly.
5. S11 allowlist stays at 29 (expected — all new tenant files
   contain zero forbidden tokens).
6. Handback declares that ALL FIVE Phase-U seams (U.2 AxisCell,
   U.3 IIntelSeed, U.4 INicheRegistry, U.5 IStyleProfileRegistry,
   U.6 ISceneComposer) now hold N=2 with a non-Hindu second tenant
   — the universal-substrate hypothesis is falsifiably proven
   end-to-end across the full Phase-U seam set.

## Inviolable rules respected

- Rule #1 (lock plan first), #3 (no `--force` / `--no-verify`),
  #6 RCOS-v1 (additive only, no new Playwright gates),
  #12 (honest verdicts), #13 (audit-before-draft completed — see
  the conversation transcript audit of `IStyleProfileRegistry`,
  `BharatBootstrapStyleProfileRegistry`, `AxisCell` record shape,
  `OneVideoLaunchGate.Authorise` signature, and existing
  `StyleSeamContractTests.NullStyleProfileRegistry` reference).
- Vow #8 (innovator-architect): D7 closed by architect rather than
  bounced back to brother; N21 scope sized to close the remaining
  Phase-U gap in one phase rather than across three.

## What N21 does NOT do (honest deferrals)

- Does NOT physically render T9 through Blender (still D1 → N22).
- Does NOT thread a real T9 AxisCell through `OneVideoLaunchGate.Authorise`
  end-to-end. A live signed-receipt swap for T9 would require
  building six T9 receipts (CtveDemoAuthorisationReceipt,
  ThirtySecondDemoReceipt, PerformanceContractReceipt,
  WavBundleReceipt, IdentityContinuityWitnessReceipt,
  PleN1TeluguGrammarAuditReceipt) — that is an N22 receipt-roster
  expansion, not an N21 substrate proof. (Documented honestly as
  D2-axis-cell-receipt-chain residue.)
- Does NOT touch `BharatBootstrapStyleProfileRegistry` source.
- Does NOT touch `AxisCell.cs` (record shape unchanged).
- Does NOT touch `Niche.cs` (closed enum stays closed).
- Does NOT widen the S11 regex or the allowlist.
- Does NOT delete T7 / T8 / T9 pilot or tenant files.
