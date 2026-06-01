# N13 LOCKED PLAN — CAS Cultural-Anisotropic Shader (v0)

> Charter Rule 1. Written before any code. Trigger fired by Brother
> (verbatim): `brother proceed n13 cas`. Date: 2026-05-28.

## Source authority

- BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md §15 BE-7
- BharatCinemaOSAIM/06_TECH_STACK.md §9
- src/MyBrotherMemory/TASK_BHARAT_ENGINE_BE7_BE8.md (BE-7 half;
  BE-8 TRG deferred to N14)

## Five hard alignments (Charter)

1. **Rule 1.** Locked plan first. THIS file.
2. **Rule 4.** Deterministic FP. Highlight evaluation is a
   Blake2b chain over canonical ASCII (no IEEE-754 ambiguity);
   alpha/beta are integer basis points (0..10000), rotation is
   integer milli-degrees (-360000..360000).
3. **Rule 12.** Truthful verdict. v0 is the SIGNED-MATERIAL +
   DETERMINISTIC EVALUATION layer. NO real Blender/OSL shader
   node, NO actual BRDF integration, NO real GPU render — these
   are honest "not done".
4. **Rule 13.** Forbidden substrings `pixel`/`frame`/`video` on
   signed surfaces. Use `Sample*`/`Lane*`/`Highlight*`/`Term*`.
5. **Law 15.** Additive only. New namespace
   `SharedLibrary.Intelligence.Cas.V1.Shader`. Nothing existing
   modified.

## Sub-steps

- **N13.1** `CasNativityLanes.cs` — pure-static catalogue of 5
  v0 lanes ordinal-sorted: `lane-classical`, `lane-grama`,
  `lane-lanka`, `lane-mathura`, `lane-vrindavan`. `IsLane(string)`.
- **N13.2** `CulturalAnisotropyTerm.cs` — sealed record
  `(Schema, NativityLane, int AnisotropyAlphaBp,
  int AnisotropyBetaBp, int RotationMilliDegrees,
  TermHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.cas.term.v1`. Signer Ns `cinema.cas.term`. Refusals:
  nativity-lane-not-in-catalogue, alpha-out-of-range (0..10000),
  beta-out-of-range (0..10000), rotation-out-of-range
  (-360000..360000).
- **N13.3** `CasMaterial.cs` — sealed record `(Schema,
  BaseMaterialId, AnisotropyTermsCsv, int TermCount,
  MaterialHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.cas.material.v1`. Signer Ns `cinema.cas.material`.
  AnisotropyTermsCsv canonical = sorted by NativityLane ordinal,
  each row `lane:alphaBp:betaBp:rotMilli`, joined by `;`.
  Refusals: base-material-id-empty, term-lane-duplicate,
  term-lane-not-in-catalogue, term-malformed. Empty terms list
  IS allowed (safe-default fallback to base PBR per spec).
  Helper `TryLookupTerm(csv, lane, out alphaBp, out betaBp,
  out rotMilli) → bool`.
- **N13.4** `CasShaderEvaluation.cs` — sealed record
  `(Schema, MaterialHashBlake2b, NativityLane, long Seed,
  int SampleCount, ReasonTraceCsv,
  HighlightIntensityHashBlake2b, BundleHashBlake2b,
  SignatureHex)`. SchemaTag `cinema.cas.evaluation.v1`. Signer
  Ns `cinema.cas.evaluation`. BundleHash recomputed from
  canonical concat
  `MaterialHashAscii || 0x00 || NativityLaneAscii || 0x00 ||
   seedBE8 || sampleBE4 || HighlightHashAscii`.
- **N13.5** `CasRefusalRecord.cs` — sealed record
  `(Schema, MaterialRef, NativityLane, RefusalReason,
  RecordHashBlake2b, SignatureHex)`. SchemaTag
  `cinema.cas.refusal.v1`. Signer Ns `cinema.cas.refusal`.
- **N13.6** `CasShaderEvaluator.cs` — pure-static. Ns
  `cinema.cas.shader`. `public const int SampleCount = 64`.
  `Evaluate(CasMaterial signedMaterial, string nativityLane,
  long seed) → CasShaderEvaluation` (UNSIGNED).
  Refusals: material-unsigned, nativity-lane-empty,
  nativity-lane-not-in-catalogue. Lookup term (alphaBp, betaBp,
  rotMilli); if absent, FALLBACK (alpha=10000, beta=10000,
  rotMilli=0). Per sample i=0..63:
   `digest = Blake2b(materialHashAscii || 0x00 ||
   nativityLaneAscii || 0x00 || seedBE8 || iBE4 || alphaBE4 ||
   betaBE4 || rotBE4)`.
  Concatenate first 8 bytes of each digest → final
  HighlightIntensity = Blake2b over that 512-byte buffer
  → hex64. ReasonTraceCsv =
  `cas-nativity=<lane>;cas-alpha-bp=<n>;cas-beta-bp=<n>;
   cas-rot-milli=<n>;cas-fallback=<true|false>`.
- **N13.7** `CasGate.cs` — Ns `cinema.cas.gate`. FamilyNs
  `cinema.cas`. AuditDetail `material-violation`. Two methods:
  - `Validate(material, evaluation, eExp, n)`: both sigs verify
    + MaterialHash binding + re-Evaluate reproduces
    HighlightIntensityHashBlake2b + ReasonTraceCsv +
    recomputed BundleHash matches.
  - `ValidateRefusal(refusal, eExp, n)`: sig verifies.
- **N13.8** `tests/StackDiscipline/CasLockGate.cs` — env
  `RUN_N13_LOCK=1`, Ns `n13.cas.shader.lock`. RSA D=2753,
  E=17, N=3233. 12 facts G-N13-1..G-N13-12. G-N13-1 + G-N13-12
  ungated.

## 12 falsifying gates (matched to G-CAS1..G-CAS3 spec)

- **G-N13-1** (ungated) pins all SchemaTags, all Ns, FamilyNs,
  AuditDetail, SampleCount==64, Lanes.Count==5,
  Lanes[0]=="lane-classical".
- **G-N13-2** CulturalAnisotropyTerm roundtrip (Vrindavan term).
- **G-N13-3** CasMaterial roundtrip (gold with 2 lane terms).
- **G-N13-4** CasShaderEvaluation hand-built roundtrip.
- **G-N13-5** CasRefusalRecord roundtrip.
- **G-N13-6** **G-CAS1**: Evaluator determinism — same
  (material, nativity, seed) twice ⇒ identical
  HighlightIntensityHashBlake2b + Signature.
- **G-N13-7** **G-CAS3**: Vrindavan vs Lanka gold ⇒ DISTINCT
  HighlightIntensityHashBlake2b values.
- **G-N13-8** Safe-default fallback — material with no terms
  evaluated for Vrindavan ⇒ ReasonTraceCsv contains
  `cas-fallback=true`; evaluation still signs + verifies.
- **G-N13-9** Term refuses lane-not-in-catalogue,
  alpha-out-of-range, beta-out-of-range, rotation-out-of-range.
- **G-N13-10** Material refuses term-lane-duplicate +
  base-material-id-empty.
- **G-N13-11** **G-CAS2**: tamper AnisotropyTermsCsv on a
  signed material, re-sign so material sig verifies, but
  Gate.Validate throws `cinema.cas|material-violation` (re-Eval
  diverges).
- **G-N13-12** (ungated) Charter Rule 13 reflection over
  `CulturalAnisotropyTerm`, `CasMaterial`,
  `CasShaderEvaluation`, `CasRefusalRecord` — no property name
  contains `pixel`/`frame`/`video`.

## Definition of Done

- 12/12 G-N13 green with `RUN_N13_LOCK=1`.
- Combined 19-env-flag StackDiscipline regression: **413
  passed / 0 failed** (was 401; +12).
- Full solution `dotnet build BharatContentPipelineV3.slnx`:
  **0 errors**, 220 warnings, 0 BCO001 delta.
- Repo memory updated.

## Honest "NOT done" (declared up-front)

- No real Blender/OSL shader node — Evaluator emits a
  deterministic hash, NOT a rendered highlight value.
- No actual BRDF integration, no specular/fresnel falloff
  computation in shader terms — the hash chain is a
  determinism witness only, NOT a physically-correct shader.
- No GPU integration, no Cycles/Eevee plugin.
- No CAS↔BPF binding yet (CasShaderEvaluation is standalone;
  not folded into a BpfIntermediate reason-trace tile).
- 5-lane v0 catalogue only — full nativity lane set deferred.
- Alpha/beta are dimensionless basis points; v0 carries no
  physical anisotropy parameterisation.
- No A/B visual proof for G-CAS3 — only hash divergence
  (declared deferred; needs real render).

## Next reserved trigger (Brother only, verbatim)

`brother proceed n14 trg`.

---

## 🟢 GATE-SEALED (development) — 2026-05-28

- Plan: N13 — CAS Cultural-Anisotropic Shader
- Substrate folder: `src/SharedLibrary/Intelligence/Cas/V1/Shader/`
- Lock-gate file: `tests/StackDiscipline/CasLockGate.cs`
- Env flag: `RUN_N13_LOCK=1`
- Stage: Stage-1 development substrate sealed; Stage-2 testing-master-epic pending real-artifact UAT.
- Audit reference: `src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md`
- Charter Rule 8 compliance: lock gate present with ≥10 falsifying facts under env flag.
- Brutal-honest caveat (Vow-4): development-sealed does not equal product-proven. Real-artifact end-to-end proof deferred to Stage-2 epic.
