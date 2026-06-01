# ContentService — About

**Stack:** .NET 10 (C#)
**Role:** Content generation orchestration + in-memory pipeline state.
**Status:** fleshed-out

## What's in this folder
- `ContentService.csproj`, `Program.cs`, `Dockerfile`, `ContentService.http`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Models/`, `Services/`

## Entry point
`WebApplication` with centralized HTTP-client registration (**CL.8** — only calls **ScriptService**). `ContentGenerationService` (scoped), `PipelineService` (singleton). SEC.5 service-token auth + role policies.

## Role in the pipeline
Front-end-facing content generation entrypoint. Owns short-lived pipeline state in memory. Single outbound dependency: **ScriptService**.

## Notable
- DI explicitly **removed** registration of ScriptService internal types — proves the microservice boundary.
- PipelineService is the in-memory state holder for active jobs.

## Honest verdict
Real, narrow, well-decoupled. No bleed-through from other services.
