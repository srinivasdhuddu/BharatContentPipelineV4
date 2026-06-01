# TASK — Architectural · FirstMovie Quarantine + BharatCinemaOSDirector Sibling

| Field | Value |
|---|---|
| Source MD | `_moved/src/CompletedAlready/02_ARCHITECTURAL_VERDICT.md` (deleted by this audit; content preserved here) |
| Where | New: `src/BharatCinemaOSDirector/`; Existing: 14 quarantined files under `src/OrchestratorService/Services/FirstMovie/`, `src/AssetFactoryService/Services/FirstMovie/`, `src/VoiceService/` |
| Phase | B (foundational — must land before Streams 3–9 wire into render) |
| % complete | **0 %** (sibling not built; quarantine boundary unenforced) |
| Verdict | **NOT ACHIEVED** |

## What the source MD said

`02_ARCHITECTURAL_VERDICT.md` split `src/` into:

- **HALF A — KEEP** — the working substrate (SharedLibrary, IntelligenceService, ValidationService, AssetIntelligenceService, AssetFactoryService/Services/, CinemaOS/, CinematicRenderService engines, BlenderWorker, IndicTtsService, VoiceService providers, all the sidecar services, tests/IntegrationTests).
- **HALF B — QUARANTINE** — 14 `FirstMovie*.cs` files across `OrchestratorService/Services/FirstMovie/` (9 files + 1 controller), `AssetFactoryService/Services/FirstMovie/` (2 files), `VoiceService/` (2 files).

**Quarantine rule (per Charter Law 15 — never delete):** files stay on disk, build still compiles, but **no Bharat Cinema OS code calls into them**.

**Proposed remedy:** new sibling `src/BharatCinemaOSDirector/` (~10–15 files) that calls **only Half A**, replacing what FirstMovie tried to do — but designed for the journey-film case from day one, not retrofitted from talking-head.

## What code shows today

- All 14 quarantined files still on disk under their original paths. Verified existing (untouched by this audit).
- No `BharatCinemaOSDirector/` sibling project exists.
- No compile-time / test-time gate currently prevents non-FirstMovie code from calling into the quarantined classes.

## Acceptance criteria

1. **Sibling project created:** `src/BharatCinemaOSDirector/BharatCinemaOSDirector.csproj` + project reference in `BharatContentPipelineV3.slnx`.
2. **Director responsibilities (per source MD):** owns director / sequence / Telugu poetry / nativity decisions. Calls **only**: SharedLibrary, IntelligenceService, ValidationService, AssetIntelligenceService, AssetFactoryService/Services/, CinemaOS/, CinematicRenderService engines, BlenderWorker, IndicTtsService, VoiceService providers.
3. **Quarantine boundary test:** a Roslyn analyzer **or** unit test inspects `BharatCinemaOSDirector` assembly references and **fails the build** if any `FirstMovie*` symbol is referenced.
4. **Charter Law 15 honoured:** zero `FirstMovie*.cs` file is deleted, renamed, or moved.
5. **Director module skeleton:** ~10–15 files (per source MD), each a sealed record / pure-static class / primary-ctor service. Reason-trace `Ns = "bharat.cinema.os.director.<axis>"`.

## Gate

- Charter test suite green.
- Quarantine-boundary test fires green (no FirstMovie reference detected from Director).
- Determinism: same `CinemaOsRequest` → identical director-emitted plan canonical JSON.
- Playwright phase gate.

## Notes / disclosure

- This task is **cross-cutting**: it is the architectural prerequisite for Streams 3–9 to be wired through a single director surface rather than re-using the quarantined orchestration.
- Source MD also explicitly notes the FirstMovie layer is "forensic record of what we learned" — that framing is preserved here verbatim by reference.
