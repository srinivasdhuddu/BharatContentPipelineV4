# IntelligenceService — About

**Stack:** .NET 10 (C#)
**Role:** BNOS narrative intelligence persistence + reasoning. Owns DB schema `intel` (ADR-0010).
**Status:** fleshed-out

## What's in this folder
- `IntelligenceService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Services/`

## Entry point
`WebApplication` with EF Core + SqlServer. `IntelMigrationRunner` (HostedService) bootstraps schema on startup. CORS enabled.

## Role in the pipeline
The brain's long-term memory:
- narrative planning records
- measured artifact scoring
- narrative mutation history
- intent constraints
- audience trace
- memory threads
- causal edges

**NarrativeService** writes here as the self-correction loop closes (BNOS Commit 8c).

## Notable
- Single-writer per ADR-0010 (schema `intel`).
- Multiple repositories (scoped) — plotting, artifact scoring, mutation.
- JSON camelCase naming policy.

## Honest verdict
Real EF Core + SqlServer persistence. Repositories are wired. The cognitive intelligence (Level 2) layers BEHIND these contracts; not in front, per charter.
