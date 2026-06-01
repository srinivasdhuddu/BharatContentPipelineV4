# SceneIntelligenceService — About

**Stack:** .NET 10 (C#)
**Role:** Verb ontology + reasoning + continuity engine. Pre-render scene planning.
**Status:** fleshed-out

## What's in this folder
- `SceneIntelligenceService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Models/`, `Services/`

## Entry point
`WebApplication`. Three stateless deterministic singletons:
- `IVerbOntology` → `SeededVerbOntology`
- `IReasoningEngine` → `DeterministicReasoningEngine`
- `IContinuityEngine` → `DefaultContinuityEngine`

Plus: cost estimator, plan builder, neural storyboard cache (in-memory v1).

## Role in the pipeline
Plans scenes before they are rendered. Verb ontology = action vocabulary; reasoning = beat justification; continuity = no jump-cuts / no broken state across shots.

## Notable
- Deterministic by contract (no random state).
- Neural Storyboard Cache is in-memory v1 — swaps to persistent later behind same interface.
- `Program` public for `WebApplicationFactory`.

## Honest verdict
Real planner. Deterministic. The smart-cache is v1 (in-memory) and labelled as such.
