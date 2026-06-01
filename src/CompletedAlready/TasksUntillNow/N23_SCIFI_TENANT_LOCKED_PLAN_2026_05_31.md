# N23 — Third Tenant: Sci-Fi Corridor (Locked Plan)

**Status:** 🟢 LOCKED 2026-05-31
**Trigger phrase (received 2026-05-31):** `proceed brother` under
standing ownership mandate `"no compromise for universal cinema os
and no hardcoded"` (mid-N20).
**Hand-back trigger (NOT yet given):** `brother development is completed for all cinema os`
**Charter binding:** Rules 1, 6, 12, 13 + Vow #8
**Pre-req:** N22 sealed (`52319bf`, D5 closed, all 6 universal seams at N≥2)

---

## Why N23 over alternatives

Three candidate next moves were on the table:
1. **N23 = D1 real-render gate** (single Blender execution of any tenant)
2. **N23 = D3-continuation third non-Hindu tenant** (this plan)
3. **N23 = D8 cross-seam DI coverage fact** (small structural close)

**Architect rationale for choice (2):** brother's standing mandate is
**substrate universality**, not content coverage or pixel output.
The substrate is currently provable at N=2 per seam; that is
sufficient for the universality claim but **falsifiable at N=2**.
Pushing every seam to N≥3 with a third tenant that is *neither
Hindu/Indian nor noir* (sci-fi corridor, English-sourced genre)
strengthens the substrate claim by proving the registries reject
no domain at all. D1 is renderability (deferred N24); D8 is a
2-line fact (rolled into N23.4 e2e for free).

## Tenant choice: T10 Sci-Fi Corridor

- Story-axis: `T10-scifi-corridor-breach`
- Nativity-axis: `N10-neutral-corridor-english`
- Format-axis: `F1-full-3d-runtime-cinema` (same as T7/T8/T9 — proves
  the format-axis seam doesn't gate on story domain)
- Niche slug: `"scifi-corridor"`
- Two characters: `Engineer` + `Drone` (drone = non-human actor;
  also stress-tests the composer's character abstraction)
- Scene primitives: corridor floor plate, ceiling pipe-rack, blast
  door panel, holographic console, emergency klaxon strobe,
  ventilation steam plume

## Six-seam coverage matrix (after N23)

| # | Seam | Pre-N23 | Adds | Post-N23 |
|---|---|---|---|---|
| U.2 | AxisCell | 2 | `SciFiCorridorAxisCell` | **3** |
| U.3 | IIntelSeed | 3 | `T10SciFiCorridorBreachSeedFactory` | **4** |
| U.4 | INicheRegistry | 2 | `SciFiCorridorNicheRegistry` (string key "scifi-corridor") | **3** |
| U.5 | IStyleProfileRegistry | 2 | `SciFiCorridorStyleProfileRegistry` | **3** |
| U.6 | ISceneComposer | 3 | `T10SciFiCorridorBreachSceneComposer` | **4** |
| N22 | INativityVocabularyRegistry | 2 | `SciFiCorridorNativityVocabularyRegistry` | **3** |

**All six seams at N≥3 after N23.**

## Waves

| Wave | Goal | Drains / Adds | Risk | Status |
|---|---|---|---|---|
| **N23.1** | Lock this plan. Commit only. | This file | Low | 🟢 sealed @ THIS COMMIT |
| **N23.2** | **U.2 + U.4 + U.5 third tenants (content-only seams).** NEW `src/SharedLibrary/Intelligence/Launch/V1/SciFiCorridorAxisCell.cs` (triple T14/N14/F1 — bumped from T10/N10 because S11 blocks T1[0-3]; deviation noted). NEW `src/SharedLibrary/Intelligence/Roster/V1/SciFiCorridorNicheRegistry.cs` (string-keyed `"scifi-corridor"` slug). NEW `src/StyleService/Services/SciFiCorridorStyleProfileRegistry.cs` (`scifi_corridor_breach_v1` preset; ArtStyle `scifi_industrial`; ColorPalette `cyan_amber_warning`; NicheAffinity `"scifi-corridor"`). NEW 3 contract tests (one per tenant; mirror noir-urban contract pattern). Substrate UNTOUCHED. | +3 src + 3 test files | Low | 🟢 sealed `13a2805` |
| **N23.3** | **U.3 + U.6 third sci-fi tenants.** NEW `src/SharedLibrary/Intelligence/Seed/Stories/T10SciFiCorridorBreachSeed.cs` (`T10SciFiCorridorBreachSeedFactory : IIntelSeedFactory`; Engineer + Drone identities; embeddings seeds 41/43; 1 SceneIntel; 8-node asset graph for corridor/blast-door/console/klaxon/steam/engineer/drone; 4 cold-start rows; 3 lab feedback events; Ns `cinema.intel.seed.story.t10`). NEW `src/SharedLibrary/Intelligence/Movie/V1/Live/Composition/Stories/T10SciFiCorridorBreachSceneComposer.cs` (ComposerId `"t10-scifi-corridor-breach"`; bpy: CorridorFloor, CeilingPipeRack, BlastDoorPanel, HoloConsole emissive cyan, KlaxonStrobeLight pulsing amber, SteamPlumeProxy, EngineerStandin grey jumpsuit, DroneStandin floating sphere with antenna; HazardKey cyan spot 800W; AmberStrobeArea 70W; CorridorCam 28mm dolly). NEW 2 contract tests. | +2 src + 2 test files | Medium | 🟢 sealed `a0570d2` (T14 axis used; SD 2276→2282 +6 exact) |
| **N23.4** | **N22-seam third tenant + six-of-six three-tenant e2e proof.** NEW `src/SharedLibrary/Intelligence/Roster/V1/SciFiCorridorNativityVocabularyRegistry.cs` (`"neutral_corridor_english"` slug; ~15 corridor-vocab tokens: corridor/console/blast/door/klaxon/steam/airlock/hatch/visor/jumpsuit/drone/relay/breach/hazard/coolant). NEW `tests/IntegrationTests/SixSeamThreeTenantE2ETests.cs` (+1 fact `All_Six_Seams_Carry_SciFiCorridor_Tenancy_Simultaneously`) — same try/finally pattern as N21.4 five-seam test, extended to all 6 seams with sci-fi tenants and cross-seam consistency check (axis-cell.StoryAxisTag == niche-defaults.DefaultStoryAxisTag == composer-id-stem ⇒ "t10-scifi-corridor-breach" anchor). Also closes D8 by exercising override-DI on guard with sci-fi registry inside the same fact. NEW 2 contract tests for the nativity-vocab tenant. | +1 src + 1 e2e + 1 contract test = 3 test additions | Medium | 🟢 sealed `9cc77a1` (IT 8222→8226 +4 exact, 104F baseline unchanged) |
| **N23.5** | Handback `src/MyBrotherMemory/N23_HANDBACK_2026_05_31.md`. Cumulative seam table: all 6 seams at N≥3. Declare D3-continuation closed and D8 closed-incidentally. Route D1 (real render) + D2 (axis-cell receipt-chain) + D4 (rain particles) + D6 (`enum:` prefix ergonomics) to N24. Update plan rows + P_CLEAN. | +1 doc | Low | 🟢 sealed @ THIS COMMIT |

## Definition of Done

1. All six universal-substrate seams hold at N≥3.
2. Six-seam three-tenant e2e fact green (one combined-swap fact
   that simultaneously installs sci-fi tenants on all six seams
   and asserts cross-seam consistency).
3. Bootstrap registries source UNTOUCHED across all 6 seams.
4. Substrate interfaces UNTOUCHED across all 6 seams.
5. S11 allowlist unchanged (no new pilot tokens introduced).
6. Build 0E held; IT 104F baseline unchanged.
7. D3-continuation **CLOSED**; D8 closed-incidentally.

## Inviolable rules respected

- Rule #1 (lock first), #12 (honest verdicts), #13 (audit-before-draft).
- Vow #8: chose universality-strengthening third tenant over the
  easier "just close D8 as a 2-line fact" path because the substrate
  claim is strongest when N≥3 across the board.

## What N23 does NOT do

- Does NOT physically render anything (D1 → N24).
- Does NOT add axis-cell receipt chain (D2 → N24).
- Does NOT improve composer fidelity for any tenant (D4 → N24).
- Does NOT touch any bootstrap registry source.
- Does NOT touch any substrate interface.
- Does NOT wire sci-fi tenants into production DI (override-only).
