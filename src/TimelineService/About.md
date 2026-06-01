# TimelineService — About

**Stack:** .NET 10 (C#)
**Role:** Stateless compiler `WorldState` → `TimelineLayer` + `RenderIR`.
**Status:** fleshed-out

## What's in this folder
- `TimelineService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Models/`, `Services/`

## Entry point
`WebApplication`. Singletons:
- `ILaneAssigner` → `DefaultLaneAssigner`
- `ICameraPolicy` → `EmotionDrivenCameraPolicy`
- `IBeatSync`
- `IVisemeMapper`
- `ITrackCompiler`
- `IRenderIRCompiler`
- `IDirectorAgent` → `RuleBasedDirectorAgent`

## Role in the pipeline
Sits between **NarrativeService** (Conductor) and **CinematicRenderService** (executor). Compiles narrative state into the deterministic `RenderIR` contract the renderer consumes.

## Notable
- Full recompile is cheap (deterministic, stateless).
- Partial recompile events are supported via slices.
- `Program` public for `WebApplicationFactory`.

## Honest verdict
Real compiler. Deterministic. Emotion-driven camera policy is real, not a placeholder.
