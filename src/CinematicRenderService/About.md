# CinematicRenderService — About

**Stack:** .NET 10 (C#)
**Role:** Render execution gateway. Consumes `RenderIR`, drives FFmpeg + Blender backends.
**Status:** fleshed-out

## What's in this folder
- `CinematicRenderService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Engines/`, `Services/`

## Entry point
`WebApplication` on `:5012`. Deterministic singletons: `WorldSimOverlay`, `FfmpegCommandBuilder`, `FfmpegRunner`, `PreviewFrameRenderer`.

## Render engines (locked count)
- **RM.1 – RM.4** — four `IRenderEngine` implementations. Count is locked; tests guard against silent additions/removals.
- **BL.2** — `IBlenderJobService` backed by RabbitMQ. Falls back to honest `NotWired` if the bus isn't configured.

## Role in the pipeline
Consumes `RenderIR` produced by **TimelineService** and renders frames. Hands heavy 3D work to **BlenderWorker** via the bus.

## Notable
- FFmpeg runner is interface-gated so tests swap stubs without touching ffmpeg.
- Performance-score client integration for quality telemetry.

## Honest verdict
Real renderer with two real backends (FFmpeg, Blender-over-bus). Charter-clean.
