# N16 LOCKED PLAN — CCL Cinematic Comprehension Layer (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n16 ccl`. Date: 2026-05-28.

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §18 (BE-11)
- BharatCinemaOSAIM/06_TECH_STACK.md §9
- src/MyBrotherMemory/TASK_CINEMATIC_COMPREHENSION_LAYER.md

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. ALL axis values + tolerances
   are integer basis points (0..10000). AbsDelta computed in
   int. NO floats, NO neural net, NO learned weights. NO clock
   reads. Verdicts CSV sorted by (FrameIndex asc, Axis ordinal
   asc).
3. **Rule 12.** Truthful verdict. v0 ships the SIGNED-DECLARATION
   + SIGNED-OBSERVATION + DETERMINISTIC PER-AXIS VERDICT +
   SIGNED VerificationReport substrate. NO FFmpeg decode, NO
   Itti-Koch saliency primitive, NO viseme classifier, NO HSL
   character signature, NO shadow-direction test, NO Film#1
   end-to-end attach — those are honest "not done".
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on
   signed surfaces. NOTE: spec text says `FrameIndex`; we use
   `SampleIndex` to honour Rule 13. Use `VideoNodeId`?
   `VideoNodeId` contains `video` — REJECTED. Use
   `CompositionRef` instead. `Lipsync`, `Attention`, `Rasa`,
   `Continuity`, `NoIllusion` axes are tagged strings, never
   property names.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Ccl.V1.Verifier`. Nothing
   existing modified.

## Sub-steps

- **N16.1** `CclVerificationAxes.cs` — pure-static catalogue of
  5 v0 axes, ordinal-sorted: `axis-attention`,
  `axis-continuity`, `axis-lipsync`, `axis-no-illusion`,
  `axis-rasa`. `IsAxis(string)`.

- **N16.2** `CclAxisDeclaration.cs` — sealed record `(Schema,
  CompositionRef, int SampleIndex, Axis, int ExpectedValueBp,
  int ToleranceBp, DeclHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.ccl.declaration.v1`. Signer Ns
  `cinema.ccl.declaration`. Refusals: composition-ref-empty,
  sample-index-negative, axis-not-in-catalogue,
  expected-value-out-of-range (0..10000),
  tolerance-out-of-range (0..10000).

- **N16.3** `CclAxisObservation.cs` — sealed record `(Schema,
  CompositionRef, int SampleIndex, Axis, int ObservedValueBp,
  ObsHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.ccl.observation.v1`. Signer Ns
  `cinema.ccl.observation`. Refusals: composition-ref-empty,
  sample-index-negative, axis-not-in-catalogue,
  observed-value-out-of-range (0..10000).

- **N16.4** `CclAxisVerdict.cs` — sealed record `(Schema,
  CompositionRef, int SampleIndex, Axis, int ExpectedValueBp,
  int ObservedValueBp, int ToleranceBp, int AbsDeltaBp,
  bool Pass, ReasonTraceTag, VerdictHashBlake2b, SignatureHex)`.
  SchemaTag `cinema.ccl.verdict.v1`. Signer Ns
  `cinema.ccl.verdict`. Refusals: composition-ref-empty,
  sample-index-negative, axis-not-in-catalogue,
  reason-trace-tag-empty.

- **N16.5** `CclVerificationReport.cs` — sealed record `(Schema,
  CompositionRef, int SampleCount, int AxisCount,
  int VerdictCount, int PassCount, int FailCount,
  bool OverallPass, long Seed, VerdictsCsv,
  BundleHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.ccl.report.v1`. Signer Ns `cinema.ccl.report`.
  BundleHash recomputed from canonical concat
  `CompositionRefAscii || 0x00 || sampleCountBE4 ||
  axisCountBE4 || verdictCountBE4 || passCountBE4 ||
  failCountBE4 || overallPassBE1 || seedBE8 ||
  VerdictsCsvAscii`. Sign() recomputes BundleHash.

- **N16.6** `CclRefusalRecord.cs` — sealed record `(Schema,
  CompositionRef, Axis, RefusalReason, RecordHashBlake2b,
  SignatureHex)`. SchemaTag `cinema.ccl.refusal.v1`. Signer
  Ns `cinema.ccl.refusal`.

- **N16.7** `CclVerifier.cs` — pure-static. Ns
  `cinema.ccl.verifier`. `VerifyAxis(signedDecl,
  signedObs)` returns UNSIGNED CclAxisVerdict. Pre-checks:
  CompositionRef binding (ordinal), SampleIndex binding,
  Axis binding. `Pass = AbsDelta <= ToleranceBp`. ReasonTraceTag
  = `ccl-axis=<axis>;ccl-sample=<n>;ccl-expected-bp=<n>;
  ccl-observed-bp=<n>;ccl-abs-delta-bp=<n>;ccl-tolerance-bp=<n>;
  ccl-pass=<true|false>`. `Verify(IReadOnlyList<signedDecl>,
  IReadOnlyList<signedObs>, compositionRef, seed)` returns
  UNSIGNED CclVerificationReport. Matches obs to decl by
  (CompositionRef, SampleIndex, Axis). VerdictsCsv = verdicts
  sorted by (SampleIndex asc, Axis ordinal asc), each row
  `sampleIndex:axis:expectedBp:observedBp:toleranceBp:
  absDeltaBp:pass`, joined by `;`. PassCount + FailCount =
  VerdictCount. OverallPass = (FailCount == 0). Counts:
  SampleCount = distinct SampleIndex count; AxisCount =
  distinct Axis count. Refusals: declarations-null,
  observations-null, declarations-empty,
  declaration-observation-count-mismatch,
  declaration-unsigned, observation-unsigned,
  declaration-observation-unmatched, composition-ref-empty.

- **N16.8** `CclGate.cs` — Ns `cinema.ccl.gate`, FamilyNs
  `cinema.ccl`, AuditDetail `report-violation`. Three methods:
  - `Validate(report, signedDecls, signedObs, eExp, n)`: report
    sig verifies; all decl + obs sigs verify; re-Verify
    reproduces VerdictsCsv (Ordinal), counts, OverallPass.
  - `ValidateVerdict(verdict, eExp, n)`: verdict.Verify.
  - `ValidateRefusal(refusal, eExp, n)`: refusal.Verify.

- **N16.9** `tests/StackDiscipline/CclLockGate.cs` — env
  `RUN_N16_LOCK=1`, Ns `n16.ccl.report.lock`. 12 facts
  G-N16-1..G-N16-12. G-N16-1 + G-N16-12 ungated.

## 12 G-N16 facts (gates mapped)

- **G-N16-1** (ungated) pins.
- **G-N16-2** declaration roundtrip.
- **G-N16-3** observation roundtrip.
- **G-N16-4** report roundtrip with hand-built fixture.
- **G-N16-5** refusal roundtrip.
- **G-N16-6** = **G-CCL1** determinism: signed
  fixture-clean ⇒ byte-identical VerdictsCsv +
  BundleHashBlake2b + SignatureHex across two Verify calls.
- **G-N16-7** = **G-CCL6** clean fixture (10 decls = 2 samples
  × 5 axes; all observed deltas ≤ tolerance) ⇒
  `OverallPass=true`, `FailCount=0`, `PassCount=10`.
- **G-N16-8** = **G-CCL2** attention drift: bump
  attention.observed by 6000bp on sample 1 (tolerance 1000bp)
  → `OverallPass=false`, `FailCount=1`. ReasonTraceTag on the
  failing verdict contains `ccl-axis=axis-attention` +
  `ccl-pass=false` + `ccl-sample=1`.
- **G-N16-9** = **G-CCL3 ∪ G-CCL4 ∪ G-CCL5** multi-axis drift:
  desync `axis-lipsync` on sample 0, swap
  `axis-continuity` on sample 1, inject
  `axis-no-illusion` on sample 0 → `FailCount=3`. Verifier
  per-axis VerifyAxis returns Pass=false for each.
- **G-N16-10** verifier refusals (4): declarations-empty,
  declaration-observation-count-mismatch (4 decls vs 5 obs),
  declaration-unsigned (clear sig), composition-ref-empty
  (assemble-time on declaration with "").
- **G-N16-11** Gate refuses tampered report — clean report
  signed; tamper its VerdictsCsv by replacing one row's
  `pass=true` with `pass=false`, clear hashes, re-sign →
  report.Verify true but re-Verify(decls,obs) produces the
  original CSV ⇒ `CclGate.Validate` throws
  `cinema.ccl|report-violation`.
- **G-N16-12** (ungated) **G-CCL7 + Charter Rule 13**.
  Reflection over 5 signed record types:
  CclAxisDeclaration, CclAxisObservation, CclAxisVerdict,
  CclVerificationReport, CclRefusalRecord. Forbidden
  substrings on property names:
  `pixel`/`frame`/`video` (Charter Rule 13),
  PLUS `llm`/`caption`/`clip`/`embedding`/`neural` (G-CCL7
  no-LLM contract — there is no learned-weight surface
  anywhere in the signed shape).

## Definition of Done

- 12/12 G-N16 facts green with `RUN_N16_LOCK=1`.
- 22-env-flag combined regression: 449 passed / 0 failed
  (437 + 12).
- Full `dotnet build BharatContentPipelineV3.slnx`: 0 errors,
  220 warnings, 0 BCO001 delta.
- Repo memory updated with N16 SHIPPED block.

## Honest "NOT done"

- NO FFmpeg / no decode — `CclVerifier.Verify` consumes
  signed `CclAxisObservation` records supplied by the caller,
  NOT pixel bytes. There is no `CclPixelDecoder`.
- NO Itti-Koch / no FFT saliency primitive — the
  "attention fidelity" axis is a SCALAR-DELTA test on caller-
  supplied bp values; the vision primitive is the caller's
  problem.
- NO closed-form viseme classifier — `axis-lipsync` is a
  scalar-delta witness only; no lip-pixel bounding box, no
  ARKit-52 viseme math, no A16 contract import.
- NO HSL character signature, NO silhouette moments — same
  caveat for `axis-continuity`.
- NO shadow-direction test — `axis-no-illusion` is a scalar-
  delta witness only; no NoIllusion auditor import.
- NO E37 DCA / AAD intent / PCDU sibling-tree import — the
  ground-truth source is the caller's signed Declaration list.
- NO Film#1 end-to-end attach as PCDU sibling node.
- NO 1000-rerun byte-identical claim — G-CCL1 is witnessed by
  two consecutive Verify calls producing the SAME
  VerdictsCsv + Signature.
- NO precision-recall stress test on 100 frames — G-CCL2/3/4/5
  ship as 1-sample-drift correctness witnesses each.
- Rasa-statistics catalogue (`ccl-v0/rasa-statistics.json`
  from spec) NOT shipped; rasa axis treated as a uniform
  scalar.

## Next reserved trigger (Brother only, verbatim)

`brother proceed n17 bu`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N16 — CCL Cinematic Comprehension Layer
- Substrate folder: `src/SharedLibrary/Intelligence/Ccl/V1/Verifier/`
- Lock-gate file: `tests/StackDiscipline/CclLockGate.cs`
- Env flag: `RUN_N16_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
