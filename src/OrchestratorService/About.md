# OrchestratorService — About

**Stack:** .NET 10 (C#)
**Role:** Master orchestrator of the entire Cinema OS pipeline.
**Status:** fleshed-out

## What's in this folder
- `OrchestratorService.csproj`, `Program.cs`, `Dockerfile`, `OrchestratorService.http`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Hubs/`, `MessageHandlers/`, `Migrations/`, `Models/`, `Sagas/`, `Services/`, `Stages/`

## Entry point
`WebApplication` with **Hangfire** (SqlServer storage, SQL compat 180) for durable job scheduling + visibility. EF Core `PipelineDbContext`. Redis (`StackExchange.Redis`) for fast state.

## Subsystems
- **MessageHandlers/** — `RenderMessageHandler` and friends (event-driven routing).
- **Sagas/** — long-running workflow saga pattern.
- **Stages/** — multi-step pipeline choreography.
- **Migrations/** — EF Core schema evolution history.
- **Hubs/** — SignalR real-time dashboard streams.

## COST.Bridge
Central cost-event **sink** for all metering producers (ScriptService, VoiceService, …). Aggregates `CostMeterRecordedEvent` into the ledger.

## Role in the pipeline
Owns "the whole movie" job state. Schedules, dispatches, monitors, retries, completes. Receives YouTube upload completion callbacks. The backbone everything else hangs off.

## Honest verdict
Production-shaped orchestrator. Hangfire-durable, saga-driven, cost-aware. Real backbone — not a stub.
