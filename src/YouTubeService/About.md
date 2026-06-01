# YouTubeService — About

**Stack:** .NET 10 (C#)
**Role:** YouTube upload integration + orchestrator completion callback.
**Status:** fleshed-out

## What's in this folder
- `YouTubeService.csproj`, `Program.cs`, `Dockerfile`, `YouTubeService.http`
- `appsettings.*.json`
- `Config/`, `Controllers/`, `Models/`, `Services/`, `Utilities/`

## Entry point
`WebApplication`. `IYouTubeUploadService` → `YouTubeUploadService` (`Google.Apis.YouTube.v3`). HTTP client to **OrchestratorService** for completion callbacks. P1.6 SEC.5 auth + telemetry.

## Role in the pipeline
**Cinema OS delivery endpoint.** When the pipeline produces a final MP4, this is where it goes out to the world. Callback pattern ensures Orchestrator marks the saga complete only after upload succeeds.

## Notable
- Google OAuth integration (config-driven).
- `Utilities/` for upload-resume + metadata helpers.

## Honest verdict
Real YouTube Data API v3 integration. Real callback. Real OAuth. Not a stub.
