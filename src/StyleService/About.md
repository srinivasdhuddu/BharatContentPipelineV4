# StyleService — About

**Stack:** .NET 10 (C#)
**Role:** Style profiling + LoRA registry for Indian art styles.
**Status:** fleshed-out — **A.2 / KAN-5**.

## What's in this folder
- `StyleService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.*.json`
- `Controllers/`, `Models/`, `Services/`

## Entry point
`WebApplication`. Stateless services:
- `IStyleProfileRegistry` → `SeededStyleProfileRegistry`
- `IStyleResolver` — maps `(niche, language, audience, mood)` → profile
- `IStyleMatcher` — scores assets against profile (heuristic v1)

## LoRA Registry
File-backed manifest at `LoraStyle:Root\manifest.json`. Seeded styles include:
- **Ravi Varma**
- **Pattachitra**
- **Madhubani**
- **Anime Myth**

## Role in the pipeline
Resolves "what should this scene look like?" before generation. Feeds **AssetFactoryService** generators.

## Honest verdict
Real seeded profiles, real LoRA manifest, real resolution logic. Matcher is heuristic v1 — swappable.
