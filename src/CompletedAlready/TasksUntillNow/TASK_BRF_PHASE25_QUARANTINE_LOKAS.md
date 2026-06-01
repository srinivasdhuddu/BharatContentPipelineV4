# Task A36 — BRF Phase 25 · Quarantine & Re-type the 12 Lokas — **AIM-AMEND-A**

> **Scope.** Chetana-Kshetra / Behavioral Reality Field layer (Level 4, post-Film#1). **Phase 25** of [`BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](../../BharatCinemaOSAIM/21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md). First task of the BRF range.
> **Status:** 0 % — locked. Awaiting brother's Phase-25 trigger phrase.
> **Honesty (Law 18):** §7.1 of [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md) currently locks the 12 named lokas inside the Mythology genre. The 9-Dials taxonomy lock ([`18_TAXONOMY_LOCK.md`](../CompletedAlready/_moved/src/MyBrothersRealHelp/18_TAXONOMY_LOCK.md), Dial 1 = 12 genres) requires worlds usable across all twelve genres. Naïve partition = ~120 hand-authored worlds, breaks T720 budget per [`16_QUALITY_BUDGET_INNOVATION.md`](../../BharatCinemaOSAIM/16_QUALITY_BUDGET_INNOVATION.md), violates Law 3. This task corrects that bug **without deleting a single byte of brother's original §7.1 text** (Law 15).

## 1. Why this exists

The 12-loka table (Vrindavan … Utsava + Antaranga) is **good content with wrong typing**. Same coordinates, wrong category. The fix is structural: convert each loka from "Mythology folder entry" to **`LokaAnchor` — a signed point on the Bhāva-Kshetra manifold** whose genre eligibility is determined by Genre Policy traversal (deferred per Phase 4 of lock plan), not by hard-coded mythology binding.

Phase 25 is the **foundation** of the BRF range: every subsequent phase (26 archetypes, 27 BrfState, 28 projections, 29 activation, 30 beauty, 31 resonance, 32 Film#1 gate) consumes `LokaAnchor[]`.

## 2. Primitives (sealed records, primary ctors)

```csharp
sealed record LokaAnchor(
    string                LokaAnchorId,         // canonical id e.g. "vrindavan"
    string                DisplayName,          // "Vrindavan"
    RasaVector            RasaDominance,        // 9-D, ‖·‖₁ = 1.0
    FieldBiasVector       FieldBias,            // 8-D (FieldAxis)
    PressureBiasVector    PressureBias,         // 8-D (CharacterPressureAxis)
    TerrainArchetypeId    TerrainArchetypeRef,  // → Phase 26 enum
    string                SurfaceSkinId,        // → Phase 26 skin registry
    string                CulturalLaneId,       // Dial 9
    GeometrySource        GeometrySource,       // { Anchored, PsycheOfSoulRef }
    string?               PsycheSoulRef,        // populated iff Antaranga axis-flip
    string                Seed,
    string                KernelTraceId,
    string                CanonicalHashBlake2b,
    string                SignatureRsa);

enum GeometrySource { Anchored, PsycheOfSoulRef }
```

`Antaranga` ceases to be a 13th record type. It becomes the saturated case of `GeometrySource = PsycheOfSoulRef` on any anchor (see Phase 28 G-PHASE28-3 unification proof). This deprecates [`TASK_ANTARANGA_13TH_LOKA.md`](./TASK_ANTARANGA_13TH_LOKA.md) (A10) — that task file is **superseded but not deleted** (Law 15); a deprecation banner is added pointing here.

## 3. AIM amendment (file 13 §7)

Two surgical edits to [`13_INTERACTIVE_WORLDS_AND_CHARACTERS.md`](../../BharatCinemaOSAIM/13_INTERACTIVE_WORLDS_AND_CHARACTERS.md):

1. **Insert new §7.0 — Status Quarantine** above the existing §7.1 table. Verbatim text:

   > **§7.0 — Status Quarantine (2026-MM-DD).** Table §7.1 below is preserved **verbatim** under Law 15. The 12 lokas are RE-TYPED as the first 12 `LokaAnchor` records on the Bhāva-Kshetra manifold per [`21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md`](./21_CHETANA_KSHETRA_BRF_LOCK_PLAN.md). They remain valid; their semantics widen from "Mythology worlds" to "named anchors on the cross-genre manifold." Antaranga is no longer a 13th record type — it is the saturated `GeometrySource = PsycheOfSoulRef` axis-flip on any anchor.

2. **§7.1 table text:** untouched. Byte-identical pre and post amend. Verified by G-PHASE25-1.

## 4. Brother-locked canon slot

`src/MyBrotherMemory/loka-anchors-v0/anchors.json` — signed manifest of 12 `LokaAnchor` records. Schema:

```jsonc
{
  "schema": "loka-anchors-v0",
  "kernelVersion": "0.1.0",
  "fixedUtc": "2026-05-04T12:00:00Z",
  "anchors": [
    { "lokaAnchorId": "vrindavan",   "displayName": "Vrindavan",   "rasaDominance": { "sringara": 0.40, "hasya": 0.20, "shanta": 0.15, "...": "..." }, "fieldBias": [...], "pressureBias": [...], "terrainArchetypeRef": "Grove", "surfaceSkinId": "vrindavan-monsoon-grove", "culturalLaneId": "north-vraja", "geometrySource": "Anchored", "psycheSoulRef": null, "seed": "...", "kernelTraceId": "...", "canonicalHashBlake2b": "...", "signatureRsa": "..." },
    /* … 11 more … */
  ],
  "manifestHashBlake2b": "…",
  "manifestSignatureRsa": "…"
}
```

The 12 names are the **floor** (Law 15 — never reduce). Sreeni extends this list post-Film#1; the kernel imposes no upper bound but Phase 32 measures genre-touch reuse against the live list.

Signing per Charter: canonical-JSON → Blake2b-256 → textbook RSA. Fixture key `D=2753, E=17, N=3233`.

## 5. Wiring (cross-cutting)

| Consumer | Effect |
|----------|--------|
| Phase 26 `TerrainArchetype` registry | `LokaAnchor.TerrainArchetypeRef` resolves into Σ ≤ 24 enum. |
| Phase 27 `BrfKernel.Derive` | Reads `RasaDominance`, `FieldBias`, `PressureBias` as bias priors. |
| Phase 28 `M_mirror` | At saturation 1.0 on anchor X with `PsycheSoulRef = soul_id` ⇒ byte-identical to a hand-authored Antaranga record (G-PHASE28-3). |
| Genre Policy (deferred) | Samples `LokaAnchor` per genre's rasa-trajectory; no policy hard-codes a (genre → loka) edge. |
| PCDU | Each anchor is one signed claim node; tamper → load refusal. |

## 6. Definition of Done

- §7.0 quarantine note authored in file 13; §7.1 byte-identical to pre-amend.
- `anchors.json` exists, brother-signed, 12 anchors deserialize, each round-trips Blake2b + RSA.
- Each anchor's `RasaDominance` L1-normalizes to 1.0 ± 1e-6.
- [`TASK_ANTARANGA_13TH_LOKA.md`](./TASK_ANTARANGA_13TH_LOKA.md) gains a deprecation banner pointing here; original task body preserved.
- README V5c → V5d revision header documents Phase-25 close.
- Phase-25 Playwright fixture green under `RUN_BRF_PHASE25_LOCK=1`.

## 7. Falsifying gates (`RUN_BRF_PHASE25_LOCK=1`)

- **G-PHASE25-1** §7.1 byte-identical pre/post amend (Law 15 enforcement).
- **G-PHASE25-2** All 12 anchors deserialize, hash, and RSA-verify under fixture key.
- **G-PHASE25-3** Each anchor's `RasaDominance` L1-normalized to 1.0 ± 1e-6.
- **G-PHASE25-4** Grep gate — no Mythology-genre hard-coupling in any anchor field (anchor JSON contains zero `"genre": "Mythology"` literals; genre eligibility is for the Genre Policy layer).
- **G-PHASE25-5** Tampered `anchors.json` → load refusal with signed reason `cinema.world.brf.anchor.tamper-refusal`.

## 8. Charter compliance

Sealed record, primary-ctor only. Pure-static canonicalizer + signer. SeedService for all randomness (none required here — manifest is brother-authored). `Ns = "cinema.world.brf.anchor"` echoed in every reason. Law 15: §7.1 verbatim. Law 18: if any of the 12 anchors fails L1 normalization, this phase ships an honest partial verdict, not a paraphrase.

## 9. Honest level model

This phase claims:
> *A signed, retypable migration of 12 named lokas from "Mythology folder entries" to "anchors on a cross-genre manifold," preserving every byte of brother's original §7.1 text, eliminating Antaranga as a special-case record type, and unlocking Σ ≤ 24 substrate authoring downstream.*

It does **not** claim that the manifold is now traversable, that Beauty has been measured, or that any genre other than Mythology has been served. Those are Phases 26–32.

## 10. Dependencies / coupling

- Consumes: brother's §7.1 table (verbatim), [`14_TAXONOMY_9_DIALS.md`](../../BharatCinemaOSAIM/14_TAXONOMY_9_DIALS.md), [`18_TAXONOMY_LOCK.md`](../CompletedAlready/_moved/src/MyBrothersRealHelp/18_TAXONOMY_LOCK.md) Dial 1 (12 genres), [`EmotionAxis.cs`](../CinemaOS/Eci/EmotionAxis.cs), [`FieldAxis.cs`](../CinemaOS/Field/FieldAxis.cs), [`CharacterPressureAxis.cs`](../CinemaOS/Cpf/CharacterPressureAxis.cs).
- Consumed by: Phases 26, 27, 28, 31, 32 (all subsequent BRF phases).
- Brother-canon slot: `loka-anchors-v0/anchors.json` — gating dependency. Until signed, downstream phases run in `frozen.no-anchors` mode and refuse to evaluate.
- Supersedes (without deleting): [`TASK_ANTARANGA_13TH_LOKA.md`](./TASK_ANTARANGA_13TH_LOKA.md) (A10).
