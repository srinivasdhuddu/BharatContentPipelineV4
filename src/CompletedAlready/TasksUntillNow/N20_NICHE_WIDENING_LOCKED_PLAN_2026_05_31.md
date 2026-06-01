# N20 — Niche Widening + Third Story (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31 (amended 2026-05-31 — architect pushback per Vow #8: brother corrected typist-mode question "Brother we should be have universal cinema os and no hardcoded being an architect and innovator are you capable or not?". Original plan keyed niches off the `Niche` enum — 8 Indian-rooted values, no non-Hindu slot. **Amended to evolve the U.4 `INicheRegistry` seam additively to support string-keyed niches** so universal Cinema OS is never gated by a closed enum. T7/T8 enum-keyed path stays byte-identical.)
**Trigger phrase (received 2026-05-31):** `proceed pls` (against the standing
ownership mandate `"you are now owner so requesting you for no compromise for
universal cinema os"` 2026-05-30)
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 12, 13 + Vow #8
**Pre-req:** N19 sealed (`f965797`, N=2 on `IIntelSeed` + `ISceneComposer`)

---

## Why this exists (gap closed)

N19 proved N=2 for the two **story-bound** Phase-U seams. The N19
handback named 5 width gaps (D1–D5). N20 attacks **D2 + D3
simultaneously** by introducing a story that:

- Lives in a **new niche family** (`NoirUrban`) the
  `INicheRegistry` has never seen → makes the **`INicheRegistry`/U.4
  seam reach N=2** (closes part of D2).
- Is **non-Hindu, non-Indian rooted** → directly attacks D3
  (cultural width debt).

After N20, N=2 will hold for **three** of the five Phase-U seams.
The remaining seams (`AxisCell`/U.2 and `AddBharatStyleSeams`/U.5)
get N=2 in N21.

## Design choices

- **Story id:** `T9DetectiveRainAlley`
- **Story-axis tag:** `"T9-detective-rain-alley"`
- **Niche family:** **NEW** `NoirUrban` (registered via the **string-keyed** extension of the U.4 `INicheRegistry` seam built in N20.2 — NOT by adding a value to the `Niche` enum. Universal Cinema OS must not be gated by a closed enum of Indian niches.)
- **Setting:** Late-night rainy back-alley in a generic city.
  Neon signage glow, wet asphalt, fire-escape silhouette.
  Zero Indian iconography. Zero mythological iconography. Zero
  religious iconography.
- **Lead character:** `Detective` (adult; coat + brimmed hat;
  notebook in hand).
- **Companion character:** `Informant` (slim adult; hoodie up;
  facing away).
- **Beat:** Detective approaches informant under the neon; rain
  intensifies; informant hands over a folded envelope; cut. Single
  scene, single shot, ≤ 6 s.
- **Voice/style:** reuse the existing universal `kids_bright_storybook`
  profile or `documentary_neutral` from `BharatBootstrapStyleProfileRegistry`
  — whichever has a NicheAffinity that already names something close
  to `MoralStories` or `Documentary`. Style-profile-registry expansion
  is deferred to N21.

This story shares **zero** vocabulary with T7 (Krishna/Arjuna) AND
zero vocabulary with T8 (Fisherman/coastal). The S11 ratchet must
stay green on the existing regex without contributing new matches
or new allowlist entries.

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N20.1** | Lock this plan. Commit only — no code. | This file | Low | 🟢 sealed `8891021` + amendment `ca403d4` |
| **N20.2** | **Evolve U.4 seam additively to support string-keyed niches.** Add to `src/SharedLibrary/Intelligence/Roster/V1/INicheRegistry.cs`: `NicheDefaults` gains a `string NicheKey` (the canonical opaque slug). `INicheRegistry` gains `IReadOnlyList<string> AllNicheKeys`, `NicheDefaults? TryGet(string nicheKey)`, `bool Contains(string nicheKey)`. Existing enum-keyed methods stay (default implementations on the interface translate `Niche` → string via `"enum:" + niche.ToString()` so old call sites remain byte-identical). `NullNicheRegistry` extended. `BharatBootstrapNicheRegistry` gets a string-keyed override that returns the same 8 enum-derived defaults (no new niches, no rename). NEW `src/SharedLibrary/Intelligence/Roster/V1/NoirUrbanNicheRegistry.cs` declaring ONE string-keyed niche (`"noir-urban"`) with neutral non-Hindu descriptors. NEW `tests/StackDiscipline/NoirUrbanNicheRegistryContractTests.cs` (+3 tests: pilot-vocab-free / registry-exposes-noir-urban-string-key / T7 BharatBootstrap registry remains UNCHANGED for all 8 enum values). | +1 seam evolution (additive), +1 src tenant, +1 test file | Low | 🟢 sealed `4ab5fbb` |
| **N20.3** | Add `src/SharedLibrary/Intelligence/Seed/Stories/T9DetectiveRainAlleySeed.cs` implementing `IIntelSeed` + `IIntelSeedFactory` (`T9DetectiveRainAlleySeedFactory` with `public static readonly Guid NoirSampleJobId`). 2 identities (Detective + Informant), 1 SceneIntel, asset graph for rainy-alley setting, ≥ 1 cold-start row per DecisionHead, ≥ 1 lab feedback event. NEW `tests/StackDiscipline/T9DetectiveRainAlleySeedContractTests.cs` (+3 tests: pilot-vocab-free / contract-shape / IntelSeedData.Default swap surfaces T9). | +1 src, +1 test | Low | 🟢 sealed `f2b99a3` |
| **N20.4** | Add `src/SharedLibrary/Intelligence/Movie/V1/Live/Composition/Stories/T9DetectiveRainAlleySceneComposer.cs` implementing `ISceneComposer` with `ComposerId="t9-detective-rain-alley"`. Deterministic BPY: WetAsphaltPlane, FireEscapeColumn, NeonSignPlane (with emissive material), DetectiveStandin (taller, dark coat), InformantStandin (slim, hoodie), cool-key spot + magenta-fill area + rain-streak particles (or omitted; documented honest gap). NEW `tests/StackDiscipline/T9DetectiveRainAlleySceneComposerContractTests.cs` (+3 tests: pilot-vocab-free / composer-id-distinct-from-T7-and-T8 / DefaultSceneComposer swap to T9 emits T9 markers with finalizer restoration). | +1 src, +1 test | Low | 🟢 sealed `a8157c1` |
| **N20.5** | Triple-seam end-to-end proof: NEW `tests/StackDiscipline/NicheRosterExpansionEndToEndTests.cs` (+1 combined-swap fact) that within ONE try/finally simultaneously installs `NoirUrbanNicheRegistry` as the niche tenant, swaps `IntelSeedData.Default` to `T9DetectiveRainAlleySeedFactory`, swaps `CinematicLiveMovieRunner.DefaultSceneComposer` to `T9DetectiveRainAlleySceneComposer`, observes the NoirUrban niche surfaces, T9 identities surface, T9 bpy markers surface, then restores ALL THREE seams. Proves N=2 on three Phase-U seams simultaneously. | +1 test | Low | 🟢 sealed `63ffe21` |
| **N20.6** | Handback `src/MyBrotherMemory/N20_HANDBACK_2026_05_31.md`. Honest pass/fail/skip, allowlist delta, substrate-untouched assertion, N20 closes D2 (partial) + D3. Suggest N21 for D2 (remaining seams) and D5 (NativityCharacterRegistry). Mark plan rows + P_CLEAN sealed. | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done (N20 whole-plan)

1. Three new pilot-tenant files (`NoirUrbanNicheRegistry.cs`,
   `T9DetectiveRainAlleySeed.cs`, `T9DetectiveRainAlleySceneComposer.cs`)
   live in their universal-substrate sibling folders.
2. Four new contract tests (N20.2, N20.3, N20.4, N20.5) prove the
   third Phase-U seam (`INicheRegistry`) reaches N=2 AND the two
   already-proven seams accept a *second second* tenant.
3. **Substrate is evolved additively, never rewritten.** `Niche.cs` UNTOUCHED (8 enum values preserved byte-identical). `NicheConstants.cs` UNTOUCHED. `IntelSeedData.cs` UNTOUCHED. `CinematicLiveMovieRunner.cs` UNTOUCHED. **One additive evolution** to `INicheRegistry.cs` + `BharatBootstrapNicheRegistry.cs` (new string-keyed methods, default-translation for enum-keyed methods; existing 8 enum defaults byte-identical). Verified by `git diff N19-HEAD..N20-HEAD --stat -- src/SharedLibrary/`.
4. Build 0E held; SD count grows by exactly +10 (3+3+3+1); IT
   baseline 104F/8110P/5S/8219T held exactly.
5. S11 allowlist stays at 29 (expected — T9 + NoirUrban files
   contain zero forbidden tokens by construction).
6. Handback names which width gaps moved (D2 partial-close, D3
   closed for one non-Hindu niche) and which remain open (D1
   real-render, D2 remaining seams, D5 NativityCharacterRegistry).

## Inviolable rules respected
- **Lock plan first** (rule #1): this file IS the locked plan.
- **Build product first, gate later** (rule #6 RCOS-v1): N20 is
  additive; no new Playwright gates.
- **No `--force`, no `--no-verify`** (rule #3).
- **One sealed commit per wave** (Phase U + N19 convention).
- **Honest verdicts** (rule #12) — never inflate.
- **Audit-before-draft** (rule #13): each wave begins with a grep
  against `INicheRegistry`, `IIntelSeedFactory`, `ISceneComposer`
  call sites before drafting the new tenant — to reuse the exact
  shape used by T7/T8 and surface any mismatch as a failed draft,
  never as a silent substitution.

## What N20 does NOT do (honest deferrals)

- Does NOT physically render T9 through Blender. The bpy script is
  contract-tested only. (Persists D1 — moves to N20-bis or N24.)
- Does NOT touch `BharatBootstrapStyleProfileRegistry` — style-
  profile second-tenant work is N21.
- Does NOT close `AxisCell`/U.2 or `AddBharatStyleSeams`/U.5 second-
  tenant gaps (queued for N21).
- Does NOT touch `NativityGuard.cs` (still queued for N23).
- Does NOT widen S11 regex or grow the allowlist.
- Does NOT delete or alter T7 or T8 pilot files.
