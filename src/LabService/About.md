# LabService — About

**Stack:** .NET 10 (C#)
**Role:** Asset scanner + interactive scene editor + lab HTTP dispatcher.
**Status:** fleshed-out

## What's in this folder
- `LabService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Data/`, `Models/`, `Services/`

## Entry point
`WebApplication` with EF Core + SqlServer. Outbound HTTP clients (centralized per **CL.8**) to **AssetFactoryService** + **CinematicRenderService**. CORS enabled. Polly retry integration.

## Role in the pipeline
The "operator's workbench" surface — scan filesystem assets, edit scenes interactively, dispatch generation/render jobs. **CL.5**: dropped the old MediaService client; asset generation routes to AssetFactoryService now.

## Notable
- Scene editor for interactive cinema construction.
- HTTP dispatch with Polly resilience.

## Honest verdict
Real lab/workbench service. Decoupling from MediaService is complete.
