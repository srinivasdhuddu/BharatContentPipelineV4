# VoiceService — About

**Stack:** .NET 10 (C#)
**Role:** Multi-provider TTS orchestration (Sarvam AI + AI4Bharat sidecar).
**Status:** fleshed-out — **A.1 / KAN-15**.

## What's in this folder
- `VoiceService.csproj`, `Program.cs`, `Dockerfile`, `VoiceService.http`
- `appsettings.*.json`
- `Controllers/`, `Models/`, `Services/`

## Entry point
`WebApplication` on Kestrel `:8080`. Multi-provider voice routing:
- **Sarvam AI** (Indian-language cloud TTS)
- **AI4Bharat Indic-TTS** sidecar via `IndicTtsVoiceProvider` → calls **IndicTtsService**

HTTP clients: `SarvamAI`, `IndicTts`. SignalR-ready.

## COST.Bridge (producer side)
Every TTS call is metered (same producer pattern as ScriptService). Cost events forwarded to **OrchestratorService**.

## Role in the pipeline
The .NET-side voice authority. Brokered the old MediaService TTS responsibility into a dedicated service per microservice-independence rule.

## Honest verdict
Real multi-provider, real cost metering, real character-voice routing. Charter-clean.
