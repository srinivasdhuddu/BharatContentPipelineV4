# N14 LOCKED PLAN — TRG Tile Render Graph (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n14 trg`. Date: 2026-05-28.

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 BE-8
- BharatCinemaOSAIM/06_TECH_STACK.md §9
- src/MyBrotherMemory/TASK_BHARAT_ENGINE_BE7_BE8.md (BE-8 half;
  BE-7 CAS already shipped at N13)

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. Tile input bundle is hashed via
   Blake2b over canonical ASCII + BE-encoded integers (`TileX`,
   `TileY` are int 0..65535; `Seed` is BE8; `Tier` is BE4 0..5).
   Merkle roll-up is Blake2b over canonical concat of bundle
   hashes ordered by (TileY, TileX). No IEEE-754.
3. **Rule 12.** Truthful verdict. v0 is the SIGNED-BUNDLE +
   IN-MEMORY CACHE + DIRTY-TILE SCHEDULER + MERKLE ROLL-UP
   layer. NO disk-backed cache, NO real RARG dispatch, NO real
   tile re-render — those are honest "not done".
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on
   signed surfaces. Use `Composition*`/`Tile*`/`Sample*`/`Slice*`.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Trg.V1.Graph`. Nothing existing
   modified.

## Sub-steps

- **N14.1** `TileInputBundle.cs` — sealed record
  `(Schema, CompositionId, int TileX, int TileY,
  GeometrySliceHashBlake2b, LightingSliceHashBlake2b,
  CharacterSliceHashBlake2b, long Seed, int Tier,
  BundleHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.trg.bundle.v1`. Signer Ns `cinema.trg.bundle`.
  Refusals: composition-id-empty, tile-x-out-of-range (0..65535),
  tile-y-out-of-range (0..65535), geometry-slice-hash-empty,
  lighting-slice-hash-empty, character-slice-hash-empty,
  tier-out-of-range (0..5). BundleHash recomputed from canonical
  concat `CompositionIdAscii || 0x00 || tileXBE4 || tileYBE4 ||
  GeoHashAscii || 0x00 || LightHashAscii || 0x00 ||
  CharHashAscii || 0x00 || seedBE8 || tierBE4`. Sign()
  recomputes BundleHash so any tamper breaks the binding.

- **N14.2** `TrgTileSlice.cs` — sealed record
  `(Schema, CompositionId, int TileX, int TileY,
  InputBundleHashBlake2b, int SampleByteCount, ReasonTraceCsv,
  SliceHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.trg.slice.v1`. Signer Ns `cinema.trg.slice`. Refusals:
  composition-id-empty, tile-x-out-of-range, tile-y-out-of-range,
  input-bundle-hash-empty, sample-byte-count-non-positive,
  reason-trace-csv-empty. SliceHash recomputed from canonical
  concat `CompositionIdAscii || 0x00 || tileXBE4 || tileYBE4 ||
  InputBundleHashAscii || 0x00 || sampleByteCountBE4 ||
  ReasonTraceCsvAscii`. Sign() recomputes SliceHash.

- **N14.3** `TrgCompositionMerkle.cs` — sealed record
  `(Schema, CompositionId, int TileCount, TilesCsv,
  CompositionHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.trg.merkle.v1`. Signer Ns `cinema.trg.merkle`. Helper
  `BuildTilesCsv(IReadOnlyList<TileInputBundle>)`: orders by
  `(TileY, TileX)` ascending, rows
  `tileX:tileY:inputBundleHash` joined by `;`. Refusals:
  composition-id-empty, tile-count-non-positive,
  tiles-list-empty, tiles-composition-mismatch,
  tiles-coord-duplicate, tiles-bundle-unsigned. CompositionHash
  recomputed from canonical concat `CompositionIdAscii || 0x00 ||
  tileCountBE4 || TilesCsvAscii`.

- **N14.4** `TrgRefusalRecord.cs` — sealed record
  `(Schema, CompositionRef, int TileX, int TileY, RefusalReason,
  RecordHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.trg.refusal.v1`. Signer Ns `cinema.trg.refusal`.

- **N14.5** `TrgTileCache.cs` — sealed CLASS (instance, for
  per-test isolation). Ns `cinema.trg.cache`. In-memory
  `Dictionary<string, TrgTileSlice>` keyed by
  `InputBundleHashBlake2b`. `bool TryGet(string, out
  TrgTileSlice?)`. `void Put(TrgTileSlice)` — refuses
  input-bundle-hash-empty, slice-unsigned, slice-binding-mismatch
  (existing entry whose SliceHash differs). `int Count`.
  Thread-safe via lock.

- **N14.6** `TrgScheduler.cs` — pure-static. Ns
  `cinema.trg.scheduler`. `Plan(IReadOnlyList<TileInputBundle>
  signedBundles, TrgTileCache cache) → (IReadOnlyList Dirty,
  IReadOnlyList<TrgTileSlice> Hits)`. For each signed bundle: if
  `cache.TryGet(bundle.BundleHashBlake2b)` → hit; else → dirty.
  Refusals: bundles-null, bundle-unsigned, cache-null.

- **N14.7** `TrgGate.cs` — Ns `cinema.trg.gate`, FamilyNs
  `cinema.trg`, AuditDetail `composition-violation`. Three
  methods:
  - `Validate(merkle, signedBundles, eExp, n)`: merkle.Verify +
    all bundles.Verify + each bundle.CompositionId ==
    merkle.CompositionId + merkle.TileCount == bundles.Count +
    `BuildTilesCsv(bundles)` ordinal-equals merkle.TilesCsv.
  - `ValidateSlice(slice, eExp, n)`: slice.Verify.
  - `ValidateRefusal(refusal, eExp, n)`: refusal.Verify.

- **N14.8** `tests/StackDiscipline/TrgLockGate.cs` — env
  `RUN_N14_LOCK=1`, Ns `n14.trg.composition.lock`. 12 facts
  G-N14-1..G-N14-12. G-N14-1 + G-N14-12 ungated.

## 12 G-N14 facts

- **G-N14-1** (ungated) pins: SchemaTags, Ns, FamilyNs,
  AuditDetail.
- **G-N14-2** TileInputBundle roundtrip + BundleHash recompute
  binding.
- **G-N14-3** TrgTileSlice roundtrip + SliceHash recompute
  binding.
- **G-N14-4** TrgCompositionMerkle Assemble from 4-bundle list +
  roundtrip; TilesCsv ordered (y,x) ascending.
- **G-N14-5** TrgRefusalRecord roundtrip.
- **G-N14-6** = **G-TRG1** cache determinism — same signed
  slice Put twice is idempotent (no exception); TryGet returns
  identical SliceHash + Signature.
- **G-N14-7** = **G-TRG2** Merkle roll-up invariance: same 4
  bundles in two different list orders produce the SAME
  CompositionHashBlake2b (Assemble sorts).
- **G-N14-8** = **G-TRG3** iteration: 4 bundles A,B,C,D signed +
  4 slices cached; build A' = A with mutated
  GeometrySliceHash → re-signed (new BundleHash). Scheduler.Plan
  on `[A',B,C,D]` returns Dirty.Count==1 (A') +
  Hits.Count==3 (B,C,D).
- **G-N14-9** = **G-TRG4** tamper cached slice → ValidateSlice
  refuses. Take signed slice; mutate ReasonTraceCsv via
  `record with` WITHOUT re-signing → slice.Verify returns
  false → Gate.ValidateSlice throws
  `cinema.trg|composition-violation`.
- **G-N14-10** bundle refusals (4): composition-id-empty,
  tile-x-out-of-range (=65536), tier-out-of-range (=6),
  geometry-slice-hash-empty.
- **G-N14-11** gate refuses tampered merkle. Build signed merkle
  for [A,B,C,D]; mutate TilesCsv (replace one row), clear
  hash+sig, re-Sign; merkle.Verify now true but TilesCsv no
  longer matches `BuildTilesCsv(bundles)` ⇒ Gate.Validate throws
  `cinema.trg|composition-violation`.
- **G-N14-12** (ungated) Charter Rule 13 reflection over 4
  signed record types — no property name contains
  `pixel`/`frame`/`video`.

## Definition of Done

- 12/12 G-N14 facts green with `RUN_N14_LOCK=1`.
- 20-env-flag combined regression: 425 passed / 0 failed
  (413 + 12).
- Full `dotnet build BharatContentPipelineV3.slnx`: 0 errors,
  220 warnings, 0 BCO001 delta.
- Repo memory `/memories/repo/pre-filmone-ladder.md` updated
  with N14 SHIPPED block.

## Honest "NOT done"

- NO disk-backed cache — `TrgTileCache` is in-memory Dictionary
  only; no SQLite/RocksDB/filesystem persistence.
- NO real RARG dispatch — `TrgScheduler.Plan` returns lists; it
  does NOT actually call any renderer for dirty tiles.
- NO real tile re-render — slice payload is captured as
  `SampleByteCount + ReasonTraceCsv + SliceHashBlake2b`, NOT
  actual pixel bytes; there is no Blender/Cycles render.
- NO PCDU sibling-node wiring — the spec's "PCDU sub-node per
  tile" structure is NOT exposed; only the canonical signed
  records.
- NO iteration-cost benchmark — G-TRG3 ships as a
  dispatch-list-correctness witness (`Dirty.Count==1`,
  `Hits.Count==3`); the "5-15% tile re-render" claim from spec
  is NOT empirically measured.
- NO BPF (N11) binding — TRG slices are standalone, not folded
  into a `BpfIntermediate` reason-trace tile.
- NO CAS (N13) binding — TileInputBundle carries no CAS
  material hash field; nativity-lane swaps do not yet thread
  through the dirty-tile diff.
- Tier range 0..5 declared at substrate; no semantic mapping
  to RARG tiers.

## Next reserved trigger (Brother only, verbatim)

`brother proceed n15 dw`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N14 — TRG Tile Render Graph
- Substrate folder: `src/SharedLibrary/Intelligence/Trg/V1/Graph/`
- Lock-gate file: `tests/StackDiscipline/TrgLockGate.cs`
- Env flag: `RUN_N14_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
