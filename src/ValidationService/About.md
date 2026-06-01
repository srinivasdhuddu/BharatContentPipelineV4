# ValidationService — About

**Stack:** .NET 10 (C#)
**Role:** Deterministic 6-scorer validation suite (BNOS Commit 8b, master-spec §C).
**Status:** fleshed-out

## What's in this folder
- `ValidationService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Scoring/`

## Entry point
`WebApplication` on Kestrel `:8080`. `DefaultValidationOrchestrator` composes the locked 6-scorer suite.

## The locked 6 (count guarded by tests)
1. `ClipScorer`
2. `InsightFaceScorer`
3. `SyncNetScorer`
4. `BrisqueScorer`
5. `AestheticScorer`
6. `PerceptualHashScorer`

## Determinism guarantee
Same artifact + same reference path → **byte-identical** score every time. Real ONNX model inference (model paths via env). Future ONNX swaps happen behind the same scorer interfaces; **the count and the suite shape are frozen**.

## Role in the pipeline
The "is this artifact actually good?" verdict. Runs after generation; feeds the intelligence + mutation loop.

## Honest verdict
Real scorers, real ONNX inference paths, real determinism contract. Lint-guarded count.
