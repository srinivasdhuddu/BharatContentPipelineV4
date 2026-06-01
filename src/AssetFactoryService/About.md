# AssetFactoryService — About

**Stack:** .NET 10 (C#)
**Role:** The **only** asset producer for the mesh. Stock libraries are explicitly rejected.
**Status:** fleshed-out

## What's in this folder
- `AssetFactoryService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.{Development}.json`
- `Config/`, `Controllers/`, `Models/`, `Services/`

## Entry point
`Program.cs` boots `WebApplication`. Pipeline: **Prompt → Generate → Validate → Normalize → StyleMatch → NativityGuard → Tag → Store**. All collaborators (mesh store, asset registry, bandit sink) registered as singletons.

## Generators (multi-resolver, V3.1)
- **Image / Sprite** — ComfyUI
- **Video** — `BlenderJobService` (RabbitMQ → BlenderWorker)
- **Voice** — `CinemaVoiceProvider`
- **Music** — deferred (honest `NotWired`)

## Role in the pipeline
Owns every generated asset's lifecycle from prompt to signed registry entry. Other services request — never generate — assets through this service.

## Notable
- Uses `SharedLibrary` (`SixLabors.ImageSharp` for thumbnails).
- Cinema OS contract-aligned providers (swappable behind same interface).
- Source comment explicitly forbids stock-library substitution.

## Honest verdict
Real generators wired for Image/Sprite/Video/Voice. Music is honest-deferred. Charter-clean.
