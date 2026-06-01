# N19 — Roster Expansion (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (already given 2026-05-31):** `okay proceed`
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 12, 13 + Vow #8
**Pre-req:** N18 Phase U sealed (`369893d`, allowlist 133→29)

---

## Why this exists

Phase U built 5 universal-substrate seams (IIntelSeed, AxisCell,
INicheRegistry, AddBharatStyleSeams, ISceneComposer). The pilot
(T7 Krishna+Arjuna at Kurukshetra) is bootstrapped behind those
seams as one story among N.

**But N is currently 1.** The claim "universal Cinema OS" is only
proven when N ≥ 2 — when a second story plugs in without touching
the substrate, without touching the pilot files, and without
tripping the ForbiddenLiteralAnalyzer or the S11 ratchet.

N19 makes N = 2.

## Design choices

**Second story must be genre-different from T7**, otherwise the proof
is empty. Locked choice:

- **Story id:** `T8FishermanStorm`
- **Story-axis tag:** `"T8-fisherman-storm"` (new sibling const,
  Charter D-2 additive)
- **Niche:** `MoralStories` (existing universal niche; same family
  the U.1 generalisation work pointed at)
- **Setting:** Indian coastal village at sunset. Beach + small wooden
  boat + storm clouds + waves. Zero mythological iconography.
- **Lead character:** `"fisherman"` (universal humanoid; weathered
  adult man; cotton lungi + tied shirt; carries a folded net).
- **Companion character:** `"child"` (universal humanoid; ~10y;
  carries an empty water gourd; watches the sea).
- **Beat:** Storm rolls in; fisherman secures the boat; child
  retreats. Single scene, single shot, ≤ 6 s.
- **Voice/style:** kids_bright_storybook profile (universal family
  already in `BharatBootstrapStyleProfileRegistry`).

This story shares ZERO vocabulary with the T7 pilot (no Krishna,
no Arjuna, no Kurukshetra, no chariot, no Bhagavad-Gita context).
The ForbiddenLiteralAnalyzer + S11 ratchet must therefore stay
green WITHOUT adding the T8 files to the allowlist.

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N19.1** | Lock this plan. Commit only — no code. | This file | Low | 🟢 sealed `2843513` |
| **N19.2** | Add `Stories/T8FishermanStormSeed.cs` implementing `IIntelSeed` + `IIntelSeedFactory`. Author 2 identities (fisherman + child), 1 scene, 1 asset graph, ≥ 1 cold-start training row, ≥ 1 lab feedback event. Reuse exact `IIntelSeed` contract from U.3. NEW contract test `Stories/T8FishermanStormSeedTests.cs` (3 facts): (a) `T8_Seed_Is_Pilot_Vocabulary_Free` (file-grep zero S11 tokens), (b) `T8_Seed_Has_Two_Identities_And_One_Scene`, (c) `IntelSeedData_Default_Swap_To_T8_Surfaces_T8_Identities` (restore original in `finally`). Add T8 file to analyzer signed allow-paths (it is a registered story file, parallel to the T7 allow-path). NO changes to `IntelSeedData` defaults — T7 stays the bootstrap. | +1 src file, +1 test file, **0 allow-path edits** (parent path `src/SharedLibrary/Intelligence/Seed/` already in `BuildAllowedPathPrefixes()`) | Low | 🟢 sealed `dbc9736` (SD +3, allowlist 29 unchanged — T8 seed contains zero forbidden tokens) |
| **N19.3** | Add `Composition/Stories/T8FishermanStormSceneComposer.cs` implementing `ISceneComposer`. Author a deterministic BPY script for the coastal-storm shot: a sand-plane, a small wooden-boat box primitive, two humanoid stand-ins (fisherman taller/brown, child smaller/pink), procedural sky with storm-grey horizon. Pattern matches T7 composer; ASCII-safe; uses argv tail `frames_dir total_frames width height samples`. NEW contract test `Stories/T8FishermanStormSceneComposerTests.cs` (3 facts): (a) `T8_Composer_Is_Pilot_Vocabulary_Free`, (b) `T8_ComposerId_Is_t8_fisherman_storm`, (c) `Runner_DefaultSceneComposer_Swap_To_T8_Returns_T8_Script` (restore in `finally`). Add T8 composer file to analyzer signed allow-paths. NO changes to `CinematicLiveMovieRunner.DefaultSceneComposer` default — T7 stays the bootstrap. | +1 src file, +1 test file, **0 allow-path edits** (parent path `src/SharedLibrary/Intelligence/Movie/V1/Live/` already in `BuildAllowedPathPrefixes()`) | Low | 🟢 sealed `36763e5` (SD +3, allowlist 29 unchanged — T8 composer contains zero forbidden tokens) |
| **N19.4** | Tenant-override end-to-end proof: NEW `Tests/StackDiscipline/RosterExpansionEndToEndTests.cs` proving that within a `try/finally` block the harness simultaneously swaps BOTH `IntelSeedData.Default` AND `CinematicLiveMovieRunner.DefaultSceneComposer` to T8, observes T8 identities + T8 ComposerId + T8 bpy bytes, restores originals, and observes T7 again — proving the swap path is reversible and side-effect-free. | +1 test file | Low | 🟢 sealed `380b69b` (SD +1 = 2247, IT baseline held) |
| **N19.5** | Handback document `src/MyBrotherMemory/N19_HANDBACK_2026_05_31.md`. Honest pass/fail/skip across N19.1–N19.4. Document: N is now 2; the substrate accepted a genre-different story with zero substrate edits; S11 allowlist count actually held at 29 (T8 files contain zero forbidden tokens — better than predicted). | +1 doc file | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done (N19 whole-plan)

1. Two new pilot story files (`T8FishermanStormSeed.cs`,
   `T8FishermanStormSceneComposer.cs`) live in their `Stories/`
   folders next to the T7 siblings.
2. ~~Both T8 files are added to the analyzer signed allow-paths AND the S11 ratchet allowlist (expected count 29 → 31).~~ **CORRECTED**: T8 files needed ZERO allow-path edits (parent directories already authorised) AND ZERO allowlist entries (the bodies contain zero S11-forbidden tokens). Allowlist held at 29.
3. Three new contract tests (N19.2, N19.3, N19.4) prove tenant
   override works for `IntelSeedData.Default` AND
   `CinematicLiveMovieRunner.DefaultSceneComposer` AND both
   together, with finalizer-restoration.
4. **Substrate is not edited.** Zero `src/` files under
   `Intelligence/Movie/V1/Live/CinematicLiveMovieRunner.cs`,
   `Intelligence/Seed/IntelSeedData.cs`, or any other kernel are
   modified. Adds only.
5. Build 0E held; SD count grew by exactly +7 (3 N19.2 + 3 N19.3 + 1 N19.4 → 2240 → 2247); IT baseline 104F/8110P/5S/8219T held exactly. (Plan-line earlier said +9 = 3+3+3; corrected — N19.4 was authored as one combined-swap fact, not three.)
6. Handback documents N is now 2; suggests N20 (a non-Hindu niche
   story to widen further) as next phase.

## Inviolable rules respected
- **Lock plan first** (rule #1): this file IS the locked plan.
- **Build product first, gate later** (rule #6 RCOS-v1): N19 is
  pure additive — no new Playwright gates; existing SD + IT charter
  filter is the gate.
- **No `--force`, no `--no-verify`** (rule #3).
- **Each wave is one sealed commit** (Phase U convention).
- **Honest verdicts in commit messages** (rule #12) — never inflate.
- **Audit-before-draft** (rule #13): every wave starts with a grep
  to confirm the proposed change matches reality.

## What N19 does NOT do (honest deferrals)

- Does NOT run a real Blender render of the T8 story. The
  CinematicLiveMovieRunner live-render fixture remains filter-
  excluded as `*Live*`; a real T8 render is N20 substitution-debt.
- Does NOT delete the T7 pilot files. Pilot stays as one of the
  registered stories; deletion would leave the bootstrap empty.
- Does NOT touch `NativityGuard.cs` (queued for the
  INativityCharacterRegistry seam in a later phase).
- Does NOT widen the S11 regex or add new pilot tokens. The T8
  files must pass the EXISTING regex without contributing new
  matches.
