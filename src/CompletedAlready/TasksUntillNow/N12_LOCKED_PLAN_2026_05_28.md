# N12 LOCKED PLAN — RAS Rasa-Aware Sampler (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n12 ras`. Date: 2026-05-28.

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 BE-3
- BharatCinemaOSAIM/06_TECH_STACK.md §9
- src/MyBrotherMemory/TASK_RASA_AWARE_SAMPLER.md

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. Sample dispatch derived
   step-by-step from `Blake2b(mapHashAscii || 0x00 || seedBE8 ||
   stepBE4)`. Same `(seed, map)` ⇒ byte-identical dispatch order
   (G-RAS1).
3. **Rule 12.** Truthful verdict. v0 is the SAMPLER PLANNER +
   signed-dispatch descriptor layer. NO real Cycles/OptiX/Embree
   plugin; NO SSIM/LPIPS quality benchmark; NO real render
   integration. These are honest "not done".
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on
   signed surfaces. Spec text uses `pixelX/pixelY` but signed
   property names will use `SampleX`/`SampleY`/`GridX`/`GridY`/
   `Width`/`Height` only.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Ras.V1.Sampler`. Nothing existing
   modified.

## Sub-steps

- **N12.1** `AttentionImportanceMap.cs` — sealed record `(Schema,
  int Width, int Height, string WeightsBp16Csv, MapHashBlake2b,
  SignatureHex)`. SchemaTag `cinema.ras.attention.v1`. Signer Ns
  `cinema.ras.attention`. WeightsBp16Csv = Width*Height integers
  in `0..65535` joined by `,` (scan order). Refusals:
  width-non-positive, height-non-positive,
  weights-count-mismatch, weights-out-of-range,
  weights-all-zero.
- **N12.2** `RasSampleStep.cs` — readonly record struct
  `(int StepIndex, int SampleX, int SampleY)`. Not individually
  signed; folded into DispatchHash.
- **N12.3** `RasDispatchManifest.cs` — sealed record `(Schema,
  string ShotRef, MapHashBlake2b, long Seed, int Width, int
  Height, int TotalBudgetSamples, int AttentionPeakX, int
  AttentionPeakY, ReasonTraceCsv, DispatchHashBlake2b,
  BundleHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.ras.dispatch.v1`. Signer Ns `cinema.ras.dispatch`.
  ReasonTraceCsv carries `ras-weight-map-hash=<hex>;
  ras-budget-pct=<int>; ras-attention-peak-xy=<x>,<y>`
  per G-RAS3.
- **N12.4** `RasRefusalRecord.cs` — sealed record `(Schema,
  ShotRef, RefusalReason, RecordHashBlake2b, SignatureHex)`.
  SchemaTag `cinema.ras.refusal.v1`. Signer Ns
  `cinema.ras.refusal`.
- **N12.5** `RasSamplePlanner.cs` — pure-static. Ns
  `cinema.ras.planner`. `Plan(AttentionImportanceMap signedMap,
  long seed, int totalBudgetSamples, int uniformBaselineSamples,
  string shotRef) → RasDispatchManifest` (UNSIGNED, no
  BundleHash). Refusals: map-unsigned,
  total-budget-non-positive, uniform-baseline-non-positive,
  shot-ref-empty. Build CDF over weights; for step k draw bytes
  via Blake2b, interpret first 8 as uint64 → uniform
  `[0, totalWeight)` → binary-search → cell. Compute
  AttentionPeak as argmax(weights). Compute ReasonTraceCsv.
  Compute DispatchHash = Blake2b over canonical concat of
  `(stepBE4, sampleXBE4, sampleYBE4)` for k=0..N-1.
- **N12.6** `RasDispatchSigner` (in same file) — Sign recomputes
  `BundleHash = Blake2b(MapHashAscii || 0x00 ||
  DispatchHashAscii || 0x00 || shotRefAscii || 0x00 || seedBE8 ||
  totalBudgetBE4 || widthBE4 || heightBE4)`.
- **N12.7** `RasGate.cs` — Ns `cinema.ras.gate`. FamilyNs
  `cinema.ras`. AuditDetail `dispatch-violation`. Two methods:
  - `Validate(map, dispatch, eExp, n)`: both sigs verify +
    MapHash binding + Width/Height match + re-Plan reproduces
    DispatchHashBlake2b + AttentionPeak match + ReasonTraceCsv
    match + recomputed BundleHash match.
  - `ValidateRefusal(refusal, eExp, n)`: sig verifies.
- **N12.8** `tests/StackDiscipline/RasLockGate.cs` — env
  `RUN_N12_LOCK=1`, Ns `n12.ras.dispatch.lock`. RSA D=2753,
  E=17, N=3233. 12 facts G-N12-1..G-N12-12. G-N12-1 + G-N12-12
  ungated.

## 12 falsifying gates (matched to G-RAS1..G-RAS3 spec)

- **G-N12-1** (ungated) pins all SchemaTags, all Ns, FamilyNs,
  AuditDetail.
- **G-N12-2** AttentionImportanceMap roundtrip (8×8 fixture).
- **G-N12-3** RasDispatchManifest hand-built roundtrip.
- **G-N12-4** RasRefusalRecord roundtrip.
- **G-N12-5** **G-RAS1**: planner determinism — same `(seed, map)`
  twice ⇒ identical DispatchHash + Signature; tested via 32-sample
  fixture.
- **G-N12-6** Bias witness: a single hot-cell map (one cell with
  weight 65535, all others 0) ⇒ all samples land in that cell.
- **G-N12-7** Planner refuses unsigned map.
- **G-N12-8** Planner refuses non-positive budget + non-positive
  uniform baseline + empty shot-ref.
- **G-N12-9** AttentionImportanceMap.Assemble refuses
  weights-all-zero.
- **G-N12-10** Gate tamper: mutate WeightsBp16Csv then re-sign so
  sig verifies, but Gate.Validate throws
  `cinema.ras|dispatch-violation` (re-Plan diverges).
- **G-N12-11** **G-RAS3**: ReasonTraceCsv on planned manifest
  contains all three keys
  (`ras-weight-map-hash=`, `ras-budget-pct=`,
  `ras-attention-peak-xy=`).
- **G-N12-12** (ungated) Charter Rule 13 reflection over
  `AttentionImportanceMap`, `RasDispatchManifest`,
  `RasRefusalRecord` — no property name contains
  `pixel`/`frame`/`video`.

## Definition of Done

- 12/12 G-N12 green with `RUN_N12_LOCK=1`.
- Combined 18-env-flag StackDiscipline regression: **401 passed /
  0 failed** (was 389; +12).
- Full solution `dotnet build BharatContentPipelineV3.slnx`:
  **0 errors**, 220 warnings, 0 BCO001 delta.
- Repo memory updated.

## Honest "NOT done" (declared up-front)

- No real Cycles/OptiX/Embree sample-callback plugin; planner
  emits a deterministic dispatch list as an in-process record.
- No real SSIM/LPIPS quality benchmark (G-RAS2 deferred — needs
  real render). v0 ships G-RAS1 + G-RAS3 only.
- No CI 5-shot Film#1 fixture comparison.
- E37 DCA `AttentionVector` is NOT wired — AttentionImportanceMap
  is constructed directly from raw `WeightsBp16Csv` (declared
  surrogate). DCA wiring deferred to a later rung.
- No BPF (N11) reason-trace tile binding — RAS reason-trace lives
  on the dispatch manifest, not yet folded into a BPF intermediate.
- AttentionImportanceMap grid is the dispatch grid (one sample
  cell = one weight cell). No multi-resolution / mipmapped
  attention.

## Next reserved trigger (Brother only, verbatim)

`brother proceed n13 cas`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N12 — RAS Rasa-Aware Sampler
- Substrate folder: `src/SharedLibrary/Intelligence/Ras/V1/Sampler/`
- Lock-gate file: `tests/StackDiscipline/RasLockGate.cs`
- Env flag: `RUN_N12_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
