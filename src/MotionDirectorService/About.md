# MotionDirectorService — About

**Stack:** .NET 10 (C#)
**Role:** Deterministic motion direction.
**Status:** scaffold (minimal — by design)

## What's in this folder
- `MotionDirectorService.csproj`, `Program.cs`, `Dockerfile`
- `appsettings.json`
- `Controllers/`, `Services/`

## Entry point
`WebApplication` with a single binding: `IMotionDirector` → `DeterministicMotionDirector`. P1.6 SEC.5 auth + telemetry. `Program` is public for `WebApplicationFactory` tests.

## Role in the pipeline
Lightweight, deterministic-by-contract motion logic. Single-responsibility service designed to stay narrow.

## Honest verdict
**Intentionally minimal.** Not abandoned — narrow. The deterministic v1 is real; richer motion intelligence can layer in BEHIND the same `IMotionDirector` interface without forcing a rewrite. Charter-clean (pure-static-ish, deterministic, swappable).
