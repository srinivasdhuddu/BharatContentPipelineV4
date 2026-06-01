# Task A37 — BRF Phase 26 · Terrain Archetype Library (Σ ≤ 24) — **BE-18-PREP**

> **Scope.** Chetana-Kshetra / BRF layer. **Phase 26** of [`BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md). Second task of the BRF range; the **cost-ceiling guardian** of the whole plan.
> **Status:** 0 % — locked. Depends on Phase 25 (A36) anchors. Awaiting Phase-26 trigger.
> **Honesty (Law 18):** This is the falsifiable claim. If Σ ≤ 24 archetypes cannot serve all 12 genres of [`18_TAXONOMY_LOCK.md`](../CompletedAlready/_moved/src/MyBrothersRealHelp/18_TAXONOMY_LOCK.md) Dial 1, **the entire manifold thesis fails** and we admit in writing that the partition fallback is needed. Brother has not approved partition. So Σ ≤ 24 is the hill we choose to stand on.

## 1. Why this exists

One archetype × N surface-skins = N anchors. That ratio is the **5–6× authoring cost cut** that keeps Film#1 inside the T720 ceiling per [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) (Lane 1, ₹7,500 / 30 min). Genre partition (~10 lokas × 12 genres = ~120 hand-authored bundles) **does not fit**. The archetype library is what makes the manifold economically real, not just architecturally elegant.

This phase ships the substrate inventory **once**, before any kernel reads from it (Phase 27 onwards).

## 2. Primitives (sealed records + closed enum)

```csharp
enum TerrainArchetypeId
{
    Grove, Peak, Fortress, Riverbank, Ruin, UrbanGrid,
    Cave, Ocean, Desert, Vault, Threshold, Court,
    Hearth, Battlefield, TempleSanctum, Marketplace,
    Forest, Rooftop, Tunnel, Bridge, Workshop,
    Schoolyard, Hospital, Studio
    // ≤ 24 — closed. Grep gate enforced.
}

sealed record TerrainArchetype(
    TerrainArchetypeId  Id,
    string              GeometrySkeletonRef,        // → Blender skeleton blend file ref
    ScatterRuleSet      BaseScatterRules,
    WorldHandle[]       ReactionHandleBindings,     // exactly 8 (8 react-channels)
    string              AnchorHashSeed,
    string              CanonicalHashBlake2b,
    string              SignatureRsa);

sealed record SurfaceSkin(
    string              SurfaceSkinId,              // e.g. "vrindavan-monsoon-grove"
    TerrainArchetypeId  TargetArchetype,
    PaletteRef          Palette,
    MaterialLut         MaterialLut,
    AmbientBedRef       AmbientBed,
    string              CulturalLaneId,
    string              CanonicalHashBlake2b,
    string              SignatureRsa);
```

`SurfaceSkin` is the **named identity layer**. `(Grove + vrindavan-monsoon-grove)` ≠ `(Grove + thiruvavaduthurai-temple-grove)` visually, yet both share one skeleton, scatter rule set, and reaction-handle binding. The genre policy chooses the skin at sample time; no per-genre re-authoring.

## 3. Closed registry justification (why 24)

Working derivation against the 12 genres × the 12 Phase-25 anchors + commonly-required Film#1 settings:

| Archetype | Anchor mappings (subset) | Genres served |
|---|---|---|
| Grove | Vrindavan, Brindavan-monsoon | Mythology, Devotional, Romance, Educational |
| Peak | Kailasa | Mythology, Devotional, Adventure, SciFi |
| Fortress | Hastinapura | Mythology, Historical, Thriller, Adventure |
| Riverbank | Ganga-tirtha, Yamuna-ghat | Mythology, Devotional, Moral, Biography |
| Ruin | Lanka, post-war Kurukshetra | Mythology, Thriller, Fantasy, SciFi |
| UrbanGrid | Modern-Mumbai (extensible) | Thriller, Comedy, Romance, Biography, Educational |
| Cave | Patala, Pandavas-exile | Mythology, Adventure, Thriller, Fantasy |
| Ocean | Samudra, Vaikuntha-shore | Mythology, Devotional, Adventure, Fantasy |
| Desert | Dwarka-edge | Mythology, Historical, Adventure |
| Vault | Asura-bhandara | Fantasy, SciFi, Thriller, Adventure |
| Threshold | Yama-dvara | Mythology, Devotional, Moral, Thriller |
| Court | Indra-sabha, Sabha-mandapa | Mythology, Historical, Moral, Biography, Comedy |
| Hearth | Common kitchen / home | Romance, Comedy, Biography, Moral, Educational |
| Battlefield | Kurukshetra | Mythology, Historical, Thriller, Adventure |
| TempleSanctum | Tirumala-garbhagriha | Devotional, Mythology, Moral, Biography |
| Marketplace | Mathura-haat | Comedy, Romance, Biography, Educational, Historical |
| Forest | Dandakaranya (distinct from Grove — wild not cultivated) | Mythology, Adventure, Fantasy, Thriller |
| Rooftop | (modern) | Romance, Thriller, Comedy, Biography |
| Tunnel | (modern / cave-spur) | Thriller, SciFi, Adventure |
| Bridge | (transit) | Romance, Thriller, Adventure, Moral |
| Workshop | Vishwakarma-shala | SciFi, Educational, Biography, Historical |
| Schoolyard | Gurukula | Educational, Biography, Comedy, Moral |
| Hospital | (modern) | Biography, Moral, Thriller, Educational |
| Studio | (meta / inner) | Biography, Educational, Comedy, Antaranga-axis-flip |

Σ = **24**. Each genre is served by ≥ 4 archetypes. If Phase 25 anchors extend post-Film#1 and a new anchor cannot resolve into Σ ≤ 24, the falsifying gate fires and brother re-opens this lock — honest, no silent expansion.

## 4. Brother-locked canon slots

- `src/MyBrotherMemory/terrain-archetypes-v0/archetypes.json` — 24 signed `TerrainArchetype` records.
- `src/MyBrotherMemory/surface-skins-v0/skins.json` — N signed `SurfaceSkin` records (≥ 12, one per Phase-25 anchor; extensible).
- Both signed canonical-JSON → Blake2b-256 → RSA (fixture `D=2753, E=17, N=3233`).

## 5. Wiring (cross-cutting)

| Consumer | Effect |
|----------|--------|
| Phase 25 `LokaAnchor.TerrainArchetypeRef` | Must resolve to exactly one `TerrainArchetypeId`. |
| Phase 25 `LokaAnchor.SurfaceSkinId` | Must resolve to exactly one `SurfaceSkin` whose `TargetArchetype` equals the anchor's archetype ref. |
| Phase 27 `BrfKernel.Derive` | Reads `BaseScatterRules` + `ReactionHandleBindings` as substrate priors. |
| Phase 30 `BeautyKernel.H_v` | Reads `Palette` + `MaterialLut` for composition score. |
| Phase 31 `GeodesicGenerator` | Walks `(archetype, skin)` pairs; skin-only transitions are cheaper than archetype changes — geodesic prefers them. |
| Blender substrate | One skeleton per archetype = T720 budget compliant per [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) Lane 1. |

## 6. Definition of Done

- `TerrainArchetypeId` enum closed at 24 (compile-time + grep gate).
- `archetypes.json` brother-signed, 24 records, all RSA-verify.
- `skins.json` brother-signed, ≥ 12 records (one minimum per Phase-25 anchor), all RSA-verify.
- Every Phase-25 anchor resolves cleanly to `(archetypeId, skinId)`; no duplicates of archetype skeletons across anchors of the same archetype.
- Each of 12 genres served by ≥ 1 archetype (mapping table above made queryable).
- Phase-26 Playwright fixture green under `RUN_BRF_PHASE26_LOCK=1`.

## 7. Falsifying gates (`RUN_BRF_PHASE26_LOCK=1`)

- **G-PHASE26-1** `|TerrainArchetypeId enum| ≤ 24` — compile-time + runtime grep gate. Adding a 25th literal trips the build.
- **G-PHASE26-2** Every Phase-25 anchor cleanly resolves to exactly one `(archetype, skin)` pair; no anchor unmapped.
- **G-PHASE26-3** Tampered `archetypes.json` or `skins.json` → signed refusal `cinema.world.brf.archetype.tamper-refusal`.
- **G-PHASE26-4** Each of 12 genres maps to ≥ 1 archetype per the §3 table.
- **G-PHASE26-5** Cost gate — Blender skeleton count ≤ 24; this is the actual T720-budget guarantor.

## 8. Charter compliance

Sealed records, primary-ctor only. Pure-static registry loader + verifier. SeedService not used (brother-authored canon). `Ns = "cinema.world.brf.archetype"` and `cinema.world.brf.skin` echoed in every reason. Law 18: if the §3 mapping fails for any genre, this phase **does not pretend it passed** — it ships the partition admission instead. No silent expansion of the enum.

## 9. Honest level model

This phase claims:
> *A closed 24-archetype substrate inventory + extensible surface-skin registry, both signed, that resolves every Phase-25 anchor to exactly one substrate pair, demonstrably serves all 12 genres of Dial 1, and holds the T720 cost ceiling.*

It does **not** claim that any anchor renders correctly, that any kernel reads from it, or that beauty has been measured. Those are Phases 27 and 30.

## 10. Dependencies / coupling

- Consumes: Phase 25 (A36) `LokaAnchor[]`; [`18_TAXONOMY_LOCK.md`](../CompletedAlready/_moved/src/MyBrothersRealHelp/18_TAXONOMY_LOCK.md) Dial 1 genres; [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md) T720 budget contract.
- Consumed by: Phases 27, 30, 31, 32.
- Brother-canon slots: `terrain-archetypes-v0/archetypes.json` + `surface-skins-v0/skins.json` — both gating.
- Blender coupling: each archetype maps to one shared `.blend` skeleton; Phase 26 ships the registry, not the `.blend` files (those are Bharat Engine BE-1..BE-9 production work).
