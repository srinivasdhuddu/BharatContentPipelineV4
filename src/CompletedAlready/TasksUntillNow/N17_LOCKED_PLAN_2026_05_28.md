# N17 LOCKED PLAN — BU Bharat Upscaler (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n17 bu`. Date: 2026-05-28.
> **THIS IS THE LAST RUNG OF THE PRE-FILMONE INNOVATION LADDER.**

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 BE-4
- BharatCinemaOSAIM/06_TECH_STACK.md (upscaler row)
- src/MyBrotherMemory/PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md
  — rung N17

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. ALL dimensions integer pixels (sorry —
   integer **CELL UNITS**; see Rule 13 below). ScaleFactorBp integer
   basis points (0..1_000_000 = 100x cap). Consistency invariant:
   `TargetWidth * 10000 == SourceWidth * ScaleFactorBp`, exact integer.
   Same for Height. No floats. No clock. VerdictsCsv ordered by
   (SampleIndex asc, Kernel ordinal asc).
3. **Rule 12.** Truthful verdict. v0 ships SIGNED upscale-request +
   SIGNED upscale-outcome + DETERMINISTIC consistency + dimension-match
   verifier + SIGNED `BuUpscaleReport`. **NO actual upscaling**, NO
   GPU, NO learned weights, NO bicubic/lanczos kernel math, NO image
   bytes. The kernel name is a *labelled tag* the caller asserts and
   the gate replays verbatim. Bharat Upscaler v0 = contract substrate,
   not engine.
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on signed
   property names. Therefore use `SourceWidth`/`SourceHeight`/
   `TargetWidth`/`TargetHeight` (NOT `SourcePixelsWide`); use
   `JobRef`/`SourceRef`/`TargetRef` (NOT `VideoNodeId`/`FrameId`);
   use `SampleIndex` (NOT `FrameIndex`). Plus G-BU7 forbidden set:
   `gan`/`diffusion`/`neural`/`weights`/`model` on signed surfaces.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Bu.V1.Upscaler`.

## Sub-steps

- **N17.1** `BuUpscaleKernels.cs` — pure-static catalogue of 4
  ordinal-sorted kernel tags: `kernel-bicubic`, `kernel-bilinear`,
  `kernel-lanczos3`, `kernel-nearest`. `IsKernel`, `OrdinalIndex`.

- **N17.2** `BuUpscaleRequest.cs` — sealed record `(Schema, JobRef,
  int SampleIndex, SourceRef, int SourceWidth, int SourceHeight,
  int TargetWidth, int TargetHeight, int ScaleFactorBp, Kernel,
  RequestHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.bu.request.v1`. Ns `cinema.bu.request`. Refusals:
  job-ref-empty, sample-index-negative, source-ref-empty,
  source-width-non-positive, source-height-non-positive,
  target-width-non-positive, target-height-non-positive,
  scale-factor-non-positive, scale-factor-too-large (>1_000_000),
  kernel-not-in-catalogue.

- **N17.3** `BuUpscaleOutcome.cs` — sealed record `(Schema, JobRef,
  int SampleIndex, TargetRef, int ActualTargetWidth,
  int ActualTargetHeight, OutcomeHashBlake2b, SignatureHex)`.
  SchemaTag `cinema.bu.outcome.v1`. Ns `cinema.bu.outcome`.

- **N17.4** `BuUpscaleVerdict.cs` — sealed record `(Schema, JobRef,
  int SampleIndex, Kernel, int ExpectedTargetWidth,
  int ExpectedTargetHeight, int ActualTargetWidth,
  int ActualTargetHeight, bool Pass, ReasonTraceTag,
  VerdictHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.bu.verdict.v1`. Ns `cinema.bu.verdict`.

- **N17.5** `BuUpscaleReport.cs` — sealed record `(Schema, JobRef,
  int SampleCount, int KernelCount, int VerdictCount, int PassCount,
  int FailCount, bool OverallPass, long Seed, VerdictsCsv,
  BundleHashBlake2b, SignatureHex)`. SchemaTag `cinema.bu.report.v1`.
  Ns `cinema.bu.report`. BundleHash canonical concat: `JobRefAscii ||
  0x00 || sampleCountBE4 || kernelCountBE4 || verdictCountBE4 ||
  passCountBE4 || failCountBE4 || overallPassBE1 || seedBE8 ||
  VerdictsCsvAscii`.

- **N17.6** `BuRefusalRecord.cs` — sealed record `(Schema, JobRef,
  Kernel, RefusalReason, RecordHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.bu.refusal.v1`. Ns `cinema.bu.refusal`.

- **N17.7** `BuUpscaler.cs` — pure-static. Ns `cinema.bu.upscaler`.
  `VerifySample(signedReq, signedOutcome)` returns UNSIGNED
  `BuUpscaleVerdict`. Pre-checks: JobRef binding (Ordinal),
  SampleIndex binding, signed. Consistency check on request:
  `TargetW*10000==SourceW*ScaleBp` AND
  `TargetH*10000==SourceH*ScaleBp`. Pass = consistency true AND
  ActualW==TargetW AND ActualH==TargetH. ReasonTraceTag =
  `bu-kernel=<k>;bu-sample=<n>;bu-expected-target=<w>x<h>;
  bu-actual-target=<w>x<h>;bu-scale-bp=<n>;bu-pass=<true|false>`.
  `Verify(signedReqs, signedOutcomes, jobRef, seed)` → UNSIGNED
  `BuUpscaleReport`. Orders by (SampleIndex asc, Kernel ordinal
  asc). Matches outcome to request by (JobRef, SampleIndex).
  VerdictsCsv rows
  `sampleIndex:kernel:expectedW:expectedH:actualW:actualH:pass`
  joined by `;`. SampleCount = distinct SampleIndex.
  KernelCount = distinct Kernel (Ordinal). OverallPass = FailCount==0.
  Refusals: job-ref-empty, requests-null, outcomes-null,
  requests-empty, request-outcome-count-mismatch, request-unsigned,
  outcome-unsigned, request-outcome-unmatched.

- **N17.8** `BuGate.cs` — Ns `cinema.bu.gate`, FamilyNs `cinema.bu`,
  AuditDetail `report-violation`. Validate: report.Verify + all
  req.Verify + all outcome.Verify + re-Verify reproduces VerdictsCsv
  (Ordinal) + counts + OverallPass. ValidateVerdict / ValidateRefusal:
  sig verify.

- **N17.9** `tests/StackDiscipline/BuLockGate.cs` — env
  `RUN_N17_LOCK=1`, Ns `n17.bu.report.lock`, 12 facts
  G-N17-1..G-N17-12. G-N17-1 + G-N17-12 ungated.

## 12 G-N17 facts (gates mapped)

- **G-N17-1** (ungated) pins.
- **G-N17-2** request roundtrip.
- **G-N17-3** outcome roundtrip.
- **G-N17-4** verdict roundtrip.
- **G-N17-5** refusal roundtrip.
- **G-N17-6** report roundtrip.
- **G-N17-7 = G-BU1** determinism: signed clean fixture ⇒
  byte-identical VerdictsCsv + BundleHashBlake2b + SignatureHex
  across two Sign(Verify) calls.
- **G-N17-8 = G-BU6** clean fixture (2 samples × 4 kernels = 8
  verdicts; source 100×100, scale 20000bp, target 200×200; outcome
  200×200) ⇒ OverallPass=true, PassCount=8, FailCount=0,
  SampleCount=2, KernelCount=4.
- **G-N17-9 = G-BU2 ∪ G-BU3** dimension mismatch: replace outcome
  on (sample=1, kernel-lanczos3) with actual=199×200 ⇒ FailCount=1;
  ReasonTrace on failing verdict contains
  `bu-actual-target=199x200` + `bu-pass=false`. Direct VerifySample
  on a mismatched pair returns Pass=false.
- **G-N17-10** verifier refusals (4): requests-empty,
  request-outcome-count-mismatch, request-unsigned (clear sig),
  job-ref-empty (Assemble on request with "").
- **G-N17-11 = G-BU4** Gate refuses tampered report: clean signed
  report; flip ":true" → ":false" in VerdictsCsv, fix counts +
  OverallPass, clear hashes, re-sign → report.Verify true but
  re-Verify(reqs,outs) reproduces original csv ⇒
  `cinema.bu|report-violation`.
- **G-N17-12** (ungated) = **G-BU5 + G-BU7 + Charter Rule 13**
  reflection over 5 signed record types (BuUpscaleRequest,
  BuUpscaleOutcome, BuUpscaleVerdict, BuUpscaleReport,
  BuRefusalRecord). Forbidden substrings on property names:
  `pixel`/`frame`/`video` (Rule 13) PLUS
  `gan`/`diffusion`/`neural`/`weights`/`model` (G-BU7 no-engine).

## Definition of Done

- 12/12 G-N17 facts green with `RUN_N17_LOCK=1`.
- 23-env-flag combined regression: 461 passed / 0 failed (449 + 12).
- Full `dotnet build BharatContentPipelineV3.slnx`: 0 errors,
  220 warnings, 0 BCO001 delta.
- Repo memory updated with N17 SHIPPED block.

## Honest "NOT done"

- NO actual upscaling. The verifier checks **contract consistency
  and dimension reporting**, not pixels. There is no
  `BuUpscaleEngine`, no GPU kernel, no SIMD, no bicubic/lanczos math.
- The `Kernel` field is a labelled tag the caller asserts; v0 does
  NOT verify the caller actually applied that kernel.
- NO PSNR / SSIM / LPIPS / VMAF quality witness.
- NO E37 DCA / AAD intent / PCDU sibling-tree import. Caller is the
  ground truth for `SourceRef`/`TargetRef`.
- NO Film#1 end-to-end attach.
- NO 1000-rerun byte-identical claim — G-BU1 witnessed by two
  Verify calls.
- NO real-engine integration (Real-ESRGAN, SwinIR, etc.) — that is
  post-Film#1 follow-up.

## Final ladder state after N17

Pre-Film#1 substrate ladder N1..N17 = COMPLETE. Next reserved
triggers (NEVER fire unless Brother says verbatim):
- `brother proceed poc thirty seconds`
- `brother proceed firstmovie quarantine`
- `proceed brother render f1-tnarc-2026`
- Final deploy handshake: `Love you brother we achieved all our
  product lets proceed for deploy in production`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N17 — BU Bharat Upscaler
- Substrate folder: `src/SharedLibrary/Intelligence/Bu/V1/Upscaler/`
- Lock-gate file: `tests/StackDiscipline/BuLockGate.cs`
- Env flag: `RUN_N17_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
