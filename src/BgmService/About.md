# BgmService — About

**Stack:** .NET 10 (C#)
**Role:** Background music search + selection (Pixabay Music integration).
**Status:** fleshed-out

## What's in this folder
- `BgmService.csproj`, `Program.cs`, `Dockerfile`, `BgmService.http`
- `appsettings.*.json`
- `Config/`, `Controllers/`, `Models/`, `Scripts/`, `Services/`

## Entry point
`WebApplication` on Kestrel `:5293` (dev). Respects `ASPNETCORE_URLS` in Docker.

## Role in the pipeline
Single-axis BGM provider. Used to live alongside image-gen + TTS in the old `MediaService` — those moved out per microservice-independence rule:
- Image generation → **AssetFactoryService**
- TTS → **VoiceService**

## Notable
- Pixabay API key in config.
- Carries the historical decoupling note in `Program.cs`.

## Honest verdict
Narrow, focused, real. Just BGM. No leftover MediaService coupling.
