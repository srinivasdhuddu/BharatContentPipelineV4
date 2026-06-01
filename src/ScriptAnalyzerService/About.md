# ScriptAnalyzerService — About

**Stack:** .NET 10 (C#)
**Role:** Script analysis (heuristic v1).
**Status:** scaffold (minimal — by design)

## What's in this folder
- `ScriptAnalyzerService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.json`
- `Controllers/`, `Services/`

## Entry point
`WebApplication` with a single binding: `IScriptAnalyzer` → `HeuristicScriptAnalyzer`. P1.6 SEC.5 auth + telemetry.

## Role in the pipeline
Heuristic v1 script parsing/analysis. The contract is locked; a real ML analyzer can swap behind `IScriptAnalyzer` without touching call sites.

## Honest verdict
**Heuristic v1 only.** Not abandoned — narrow by design. Real ML upgrade is a contract-clean swap, not a rewrite.
