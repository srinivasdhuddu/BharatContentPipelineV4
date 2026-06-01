# TranslationService — About

**Stack:** .NET 10 (C#)
**Role:** Multi-language translation via Azure Translation API with Redis caching.
**Status:** fleshed-out

## What's in this folder
- `TranslationService.csproj`, `Program.cs`, `Dockerfile`, `TranslationService.http`
- `appsettings.*.json`
- `Controllers/`, `Models/`, `Services/`

## Entry point
`WebApplication` on Kestrel `:8080`. `ITranslationService` → `AzureTranslationService` (`Azure.AI.Translation.Text` SDK). Redis (`StackExchange.Redis`) as caching layer. Polly + resilience extensions. CORS allow-any-origin.

## Role in the pipeline
Cloud-backed translation for cross-language narrative generation + Indic-language subtitles. Cache layer cuts cost and latency on repeated phrases.

## Honest verdict
Real Azure integration. Real Redis cache. Real Polly resilience. Not a stub.
