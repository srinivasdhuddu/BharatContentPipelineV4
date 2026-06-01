# NarrativeService — About

**Stack:** .NET 10 (C#)
**Role:** The **Cinematic Conductor** chokepoint of BNOS (ADR-0012).
**Status:** fleshed-out — primary nexus

## What's in this folder
- `NarrativeService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Hubs/` (SignalR real-time), `Services/`

## Entry point
`WebApplication` on Kestrel `:8080`. Singletons:
- `INarrativeScheduler` → `TopologicalNarrativeScheduler`
- `IPerformanceCompiler`
- `IConversationScheduler`
- `IPhonemeAligner`
- `ICinematicConductor`

## Role in the pipeline
**NarrativeService IS the Cinematic Conductor** (per ADR-0012) — it is not a service that calls the conductor; it is the conductor. Every narrative beat funnels through here.

## BNOS self-correction loop (Commit 8c)
- `MutationStrategy` chain wired.
- HTTP writer pushes mutations to **IntelligenceService** for persistence.

## Notable
- SignalR `Hubs/` for real-time streaming.
- A.7 / KAN-13 core narrative orchestration.

## Honest verdict
The single most important service in the BNOS axis. Real conductor logic, real mutation loop, real persistence path. Charter-anchored.
