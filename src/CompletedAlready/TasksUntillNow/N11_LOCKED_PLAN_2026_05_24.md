# N11 LOCKED PLAN — BPF Bharat-format signed cinema intermediate (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n11 bpf`. Date: 2026-05-24.

## Source authority

- BharatCinemaOSAIM/06_TECH_STACK.md §9 (signed cinema intermediate)
- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 (BE-2)
- src/MyBrotherMemory/TASK_BHARAT_PIXEL_FORMAT.md (full spec)

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. Intensity samples hashed via Blake2b
   over little-endian 32-bit float bytes. Same inputs → byte-identical
   BPF bundle bytes.
3. **Rule 12.** Truthful verdict. v0 is the SIGNED DESCRIPTOR layer
   (sealed record + canonical JSON + Blake2b + RSA). NO real
   OpenEXR sub-format writer/reader, NO tinyexr/ImageMagick interop,
   NO actual `.exr` byte emission — these are honest "not done".
4. **Rule 13.** Charter forbidden substrings `pixel`/`frame`/`video`
   on signed surfaces. BPF abbreviation is OK on type/class names
   (substring `bpf` only). Signed property names use
   `IntensitySamples*` (not pixels), `Tile*`, `Channel*`, `Layer*`,
   `Width`, `Height` only. NO `Pixel*`/`Frame*`/`Video*` anywhere.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Bpf.V1.Container`. Nothing existing
   modified.

## Sub-steps

- **N11.1** `BpfTileGrid.cs` — pure-static. `TileWidth=16`,
  `TileHeight=16`. Helpers: `ColumnCount(width)`,
  `RowCount(height)`, `IsCoveringGrid(tiles, w, h)`.
- **N11.2** `ReasonTraceTile.cs` — readonly record struct
  `(int TileX, int TileY, string ReasonNamespacesCsv)`. NOT
  individually signed (carried inside the intermediate bundle).
- **N11.3** `ProvenanceClaim.cs` — sealed record
  `(Schema, JobId, StageId, KernelTraceCsv, long Seed,
  ClaimHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.bpf.claim.v1`. Signer Ns `cinema.bpf.claim`. Refusals:
  job-id-empty, stage-id-empty, kernel-trace-csv-empty.
- **N11.4** `BpfIntermediate.cs` — sealed record
  `(Schema, LayerName, int Width, int Height, int ChannelCount,
  int TileColumnCount, int TileRowCount,
  IntensitySamplesHashBlake2b, ReasonTraceBlockHashBlake2b,
  ProvenanceClaimHashBlake2b, BundleHashBlake2b, SignatureHex)`.
  SchemaTag `cinema.bpf.intermediate.v1`. Signer Ns
  `cinema.bpf.intermediate`. BundleHash = Blake2b over the canonical
  concat `IntensitySamplesHash || 0x00 || ReasonTraceBlockHash ||
  0x00 || ProvenanceClaimHash || 0x00 || LayerNameAscii || 0x00 ||
  widthBE4 || heightBE4 || channelBE4 || colsBE4 || rowsBE4`.
- **N11.5** `BpfRefusalRecord.cs` — sealed record
  `(Schema, IntermediateRefName, RefusalReason, RecordHashBlake2b,
  SignatureHex)`. SchemaTag `cinema.bpf.refusal.v1`. Signer Ns
  `cinema.bpf.refusal`.
- **N11.6** `BpfWriter.cs` — Ns `cinema.bpf.writer`. Pure-static.
  `Assemble(string layerName, int width, int height, int channelCount,
  float[] intensitySamples, IReadOnlyList<ReasonTraceTile> tiles,
  ProvenanceClaim signedClaim)` → UNSIGNED `BpfIntermediate`.
  Throws on layer-name-empty, width/height/channel non-positive,
  intensity-samples-length-mismatch (width*height*channelCount),
  claim-unsigned, tiles-not-covering-grid, tile-duplicate.
  `IntensitySamplesHash` = Blake2b over little-endian 32-bit float
  bytes concatenated in scan order.
  `ReasonTraceBlockHash` = Blake2b over canonical concat of tiles
  ordered by (tileY, tileX) ascending: `tileXBE4 || tileYBE4 ||
  csvLengthBE4 || csvAscii || 0x00` repeated.
- **N11.7** `BpfReader.cs` — Ns `cinema.bpf.reader`. Pure-static.
  `Verify(BpfIntermediate, BigInteger eExp, BigInteger n) →
  (bool Verified, BpfRefusalRecord? Refusal)`. Refusal UNSIGNED on
  fail. Reasons: `signature-verify-failed`,
  `intermediate-bundle-hash-empty`. Plus `LookupTile(tiles, x, y) →
  string` (returns ReasonNamespacesCsv or refuses if not found).
- **N11.8** `BpfGate.cs` — Ns `cinema.bpf.gate`. FamilyNs
  `cinema.bpf`. AuditDetail `intermediate-violation`. Two methods:
  - `Validate(intermediate, intensitySamples, tiles,
    signedClaim, eExp, n)`: intermediate sig verifies + claim sig
    verifies + re-hash IntensitySamples matches + re-hash
    ReasonTraceBlock matches + claim.ClaimHashBlake2b matches
    intermediate.ProvenanceClaimHashBlake2b + recomputed BundleHash
    matches.
  - `ValidateRefusal(refusal, eExp, n)`: sig verifies.
- **N11.9** `tests/StackDiscipline/BpfLockGate.cs` — env
  `RUN_N11_LOCK=1`, Ns `n11.bpf.intermediate.lock`. RSA D=2753,
  E=17, N=3233. 12 facts G-N11-1..G-N11-12. G-N11-1 + G-N11-12
  ungated.

## 12 falsifying gates (matched to G-BPF1..G-BPF4 spec)

- **G-N11-1** (ungated) pins: all SchemaTags, all Ns,
  AntarangaGate.FamilyNs equivalents, TileWidth==16, TileHeight==16.
- **G-N11-2** ProvenanceClaim roundtrip.
- **G-N11-3** BpfIntermediate hand-built roundtrip (tiny 2×2×3).
- **G-N11-4** BpfRefusalRecord roundtrip.
- **G-N11-5** Writer.Assemble produces hash-matching intermediate;
  Sign + Reader.Verify returns (true, null).
- **G-N11-6** Determinism: two writes with identical inputs →
  byte-identical BundleHashBlake2b + SignatureHex.
- **G-N11-7** **G-BPF1**: flip one float in intensitySamples,
  re-sign so sig verifies → Gate.Validate throws
  `cinema.bpf|intermediate-violation`.
- **G-N11-8** **G-BPF2**: tamper one tile csv, re-sign → Validate
  throws `cinema.bpf|intermediate-violation`.
- **G-N11-9** **G-BPF3** v0 surrogate: Reader.Verify with cleared
  SignatureHex returns (false, refusal) with reason
  `signature-verify-failed`; sign refusal + ValidateRefusal OK.
- **G-N11-10** **G-BPF4**: every tile in a 4×4 grid returns
  csv starting with `cinema.bpf.tile.`.
- **G-N11-11** Writer refuses tiles-not-covering-grid (drop a tile)
  and samples-length-mismatch.
- **G-N11-12** (ungated) Charter Rule 13 reflection over
  `ProvenanceClaim`, `BpfIntermediate`, `BpfRefusalRecord` —
  no property name contains `pixel`/`frame`/`video`.

## Definition of Done

- 12/12 G-N11 green with `RUN_N11_LOCK=1`.
- Combined 17-env-flag StackDiscipline regression: **389 passed /
  0 failed** (was 377; +12).
- Full solution `dotnet build BharatContentPipelineV3.slnx`:
  **0 errors**, 220 warnings, 0 BCO001 delta.
- Repo memory updated.

## Honest "NOT done" (declared up-front)

- No real OpenEXR sub-format byte emission — `BpfWriter.Assemble`
  produces a sealed descriptor record, NOT a `.exr` file on disk.
- No `tinyexr`/`ImageMagick`/`OpenImageIO` interop test.
- No actual extra-channel `BPF.ReasonUv` encoded as EXR channel —
  reason-trace tiles are an in-memory list, not packed in EXR.
- No file-system round-trip; everything is in-process.
- No tile-id varint encoding; reason-trace block is canonical
  concat of (tileX, tileY, csv) for hash purposes only.
- No HDR-aware tonemap, no DWA/PIZ compression, no chromaticities.
- v0 carries linear scene-referred float intensity samples as
  `float[]` only — no RGBA distinction beyond ChannelCount.

## Next reserved trigger (Brother only, verbatim)

`brother proceed n12 ras`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N11 — BPF Bharat-format cinema intermediate
- Substrate folder: `src/SharedLibrary/Intelligence/Bpf/V1/Container/`
- Lock-gate file: `tests/StackDiscipline/BpfLockGate.cs`
- Env flag: `RUN_N11_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
