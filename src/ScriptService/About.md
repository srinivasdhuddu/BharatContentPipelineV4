# ScriptService — About

**Stack:** .NET 10 (C#)
**Role:** Script generation via Claude API (LLM-backed).
**Status:** fleshed-out

## What's in this folder
- `ScriptService.csproj`, `Program.cs`, `Dockerfile`, `ScriptService.http`
- `appsettings.*.json`
- `Controllers/`, `Services/`

## Entry point
`WebApplication`. `IScriptGenerationService` → `OpenAIScriptService` (Claude via OpenAI-compatible interface).

## COST.Bridge (producer side)
Every LLM call is metered:
- `CostLedger` + `PricingTable` + `CostMeter` measure each call.
- `CostMeterRecordedEvent` forwarded to **OrchestratorService** as the central cost sink.
- HTTP forwarder today; **swappable to RabbitMQ** later with zero call-site churn.

## Role in the pipeline
Only outbound caller from **ContentService** (per CL.8). Produces narrative scripts that downstream services (NarrativeService, TimelineService, …) consume.

## Honest verdict
Real LLM integration, real cost metering, real cost-event forwarding. Charter-clean producer-side cost contract.
