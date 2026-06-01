# N22 — NativityVocabularyRegistry Extraction (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed pls` under standing
ownership mandate `"you are now owner so requesting you for no
compromise for universal cinema os"` (2026-05-30) reinforced by
`"no compromise for universal cinema os and no hardcoded"` (mid-N20).
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 12, 13 + Vow #8
**Pre-req:** N21 sealed (`b478b26`, all 5 Phase-U seams at N≥2)

---

## Why this exists (the last substrate hardcoding)

`src/AssetFactoryService/Services/NativityGuard.cs` is a **substrate**
file (every asset-factory pipeline runs through it) but ships with a
hard-coded `_lex` dictionary containing the literal pilot
character-family tokens:
`{"ram","sita","krishna","arjun","arjuna","shiva","vishnu","ganesh","hanuman"}`
inline. This is the last remaining genuine substrate hardcoding
named in the N20 handback as D5.

Brother's "no hardcoded" mandate cannot be satisfied while a
substrate guard hard-codes pilot vocabulary. The fix is to extract
an `INativityVocabularyRegistry` seam (architect pattern, mirrors
the U.3/U.4/U.5/U.6 Phase-U seams) so the substrate is universal
and the pilot vocabulary lives in a **bootstrap distribution** file
(content), not in the guard kernel (substrate).

N22 prioritises closing D5 (substrate) over D1 (real render) and D3
(third non-Hindu niche) because D1 and D3 are content/renderability
concerns. D5 is the last substrate-purity gap.

## Choices

- **Seam location:** `src/SharedLibrary/Intelligence/Roster/V1/`
  (next to `INicheRegistry.cs` — same architectural family).
- **Bootstrap impl:** `BharatBootstrapNativityVocabularyRegistry`
  returns the 3 current lexicons **byte-identical** to today's
  `HeuristicNativityGuard._lex` (zero behavior change). Charter
  rule #12 prevents pretending we removed pilot tokens — they move
  from substrate to bootstrap-distribution.
- **Second tenant:** `NoirUrbanNativityVocabularyRegistry` declares
  ONE nativity (`"neutral_urban_english"`) with neutral noir
  vocabulary (street / alley / neon / detective / informant /
  notebook / envelope). Bootstrap-registry is not touched.
- **Backward compat:** `HeuristicNativityGuard` keeps a parameterless
  ctor that defaults to `BharatBootstrapNativityVocabularyRegistry`,
  so the 4 existing call sites (3 in `AssetFactoryTests.cs`, 1 in
  `Program.cs` DI binding) stay byte-identical.

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N22.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed `4eeb7a8` |
| **N22.2** | Build the seam: NEW `src/SharedLibrary/Intelligence/Roster/V1/INativityVocabularyRegistry.cs` (interface + `NullNativityVocabularyRegistry`) and NEW `src/SharedLibrary/Intelligence/Roster/V1/BharatBootstrapNativityVocabularyRegistry.cs` (byte-identical 3 lexicons). Update `ForbiddenLiteralAnalyzer.BuildAllowedPathPrefixes()` + `ForbiddenLiteralManifestSigner.AllowedPathPrefixes` to add the bootstrap-registry file path. Add bootstrap-registry file to `tests/StackDiscipline/ProductPurityAllowlist.txt` (gain +1). NEW `tests/StackDiscipline/NativityVocabularyRegistryContractTests.cs` (+3 tests: pilot-vocab-free interface file / bootstrap returns the 3 Indian lexicons with exact membership / NullNativityVocabularyRegistry returns empty). | +2 src + 1 test + analyzer/manifest/allowlist edits | Medium | 🟢 sealed `042d57c` (architect deviation: bootstrap registry relocated from `Roster/V1/` to `src/SharedLibrary/FirstMovie/` because RosterSeamContractTests.Seam_Source_Is_Narrative_Free forbids pilot tokens in any `Roster/V1/*.cs`; existing `FirstMovie/` analyzer-allow-prefix already covers the new file so no analyzer/manifest path entries were added) |
| **N22.3** | Refactor `HeuristicNativityGuard` to accept `INativityVocabularyRegistry` (new ctor) + parameterless-ctor default to bootstrap. Remove the inline `_lex` dictionary. Substitute `vocab` lookups with `registry.TryGetLexicon(req.Nativity)`. Verify byte-identical behaviour via existing `AssetFactoryTests` (must continue to pass). After this commit `NativityGuard.cs` source contains ZERO forbidden pilot tokens. Drop `NativityGuard.cs` from `BuildAllowedPathPrefixes()` + `AllowedPathPrefixes` + S11 allowlist (net allowlist 29→29: −1 NativityGuard.cs +1 BharatBootstrapNativityVocabularyRegistry.cs from N22.2; but the substrate is now genuinely universal). | 1 substrate refactor + analyzer/manifest/allowlist edits | Medium | 🟢 sealed `f23e700` (IT 104F/8110P/5S/8219T held byte-identical) |
| **N22.4** | Second tenant: NEW `src/SharedLibrary/Intelligence/Roster/V1/NoirUrbanNativityVocabularyRegistry.cs` declares `"neutral_urban_english"` nativity with neutral noir vocabulary. NEW `tests/StackDiscipline/NoirUrbanNativityVocabularyRegistryContractTests.cs` (+3 tests: pilot-vocab-free / declares-neutral_urban_english-only / `HeuristicNativityGuard` constructed with noir registry resolves a noir asset). | +1 src + 1 test | Low | 🟢 sealed `d0c1d00` (architect deviation: tests landed in `tests/IntegrationTests/NoirUrbanNativityVocabularyRegistryContractTests.cs` because StackDiscipline does not reference AssetFactoryService) |
| **N22.5** | Handback `src/MyBrotherMemory/N22_HANDBACK_2026_05_31.md`. Honest pass/fail/skip. Declare D5 closed. Update Phase-U seam state table (now 6 seams at N≥2: 5 Phase-U + 1 N22 NativityVocabularyRegistry). Suggest N23 (real-render gate, D1) and N24 (third non-Hindu niche, D3-continuation). | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done

1. `HeuristicNativityGuard` no longer contains a hard-coded
   `_lex` dictionary or any pilot vocabulary tokens. The 4 existing
   call sites still work via the parameterless ctor.
2. `INativityVocabularyRegistry` seam lives next to `INicheRegistry`.
3. Bootstrap registry returns byte-identical lexicons (verified by
   contract test asserting membership of the original 3 vocab sets).
4. Second tenant (`NoirUrbanNativityVocabularyRegistry`) proves N=2.
5. Build 0E held; SD count grows by exactly +7 (3+0+0+3+1 — N22.3 is
   pure refactor + 0 tests because byte-identical behaviour is
   covered by the existing `AssetFactoryTests`); IT baseline
   104F/8110P/5S/8219T held exactly (the post-refactor lexicon is
   identical → no AssetFactoryTests should flip).
6. S11 allowlist stays at 29 (−1 NativityGuard.cs, +1 bootstrap
   registry).
7. Substrate hardcoding gap D5 is **CLOSED**.

## Inviolable rules respected

- Rule #1 (lock plan first), #3 (no `--force` / `--no-verify`),
  #6 RCOS-v1, #12 (honest verdicts — vocab MOVES from substrate
  to bootstrap distribution; not "removed"), #13 (audit-before-draft
  completed: HeuristicNativityGuard usages, ForbiddenLiteralAnalyzer
  + Manifest paths, existing allowlist coverage).
- Vow #8 (innovator-architect): extracting the seam rather than
  silently editing the lexicon to remove pilot words (which would
  break byte-identical behaviour for the bootstrap distribution).

## What N22 does NOT do (honest deferrals)

- Does NOT physically render any story (still D1 → N23).
- Does NOT add a third non-Hindu niche (still D3-continuation → N24).
- Does NOT touch the existing `INicheRegistry` / U.4 seam.
- Does NOT change the `INativityGuard` interface shape (`Assess`,
  `TightenPromptSuffix`, `Threshold` all stable).
- Does NOT swap the production DI binding to noir-urban registry —
  bootstrap stays the default at composition root.
