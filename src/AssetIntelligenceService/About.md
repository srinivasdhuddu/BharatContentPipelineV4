# AssetIntelligenceService — About

**Stack:** .NET 10 (C#)
**Role:** Asset registry + readiness intelligence. Owns DB schema `ai` (ADR-0010 single-writer).
**Status:** fleshed-out

## What's in this folder
- `AssetIntelligenceService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Services/`

## Entry point
`WebApplication` with EF Core + SqlServer; idempotent schema bootstrap on startup. DI binds asset registry store, global librarian, availability probe, ETA calculator, readiness gate.

## Role in the pipeline
The "do we have what we need?" service. Tracks what's been generated, what's queued, what's cold-start vs warm. AssetFactoryService writes here; orchestrators read here before scheduling work.

## Notable
- Cold-start heuristic impls are v1; future MLN.x layers swap in behind the same interfaces.
- In-process readiness gate keeps the contract simple (RPC, not bus, for the gate path).
- Single-writer ownership of schema `ai` per ADR-0010.

## Honest verdict
Cold-start v1 is real and runs. MLN.x intelligence layers are interface-ready but not wired.
