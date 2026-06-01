# Bharat Cinema OS — Director Phase Plan (BCOS-D)

> **Authority:** brother free-hand grant (2026-05-21 night). Charter Rule 1 (locked plan first) honored.
> **Reason-trace root:** `cinema.dir.*`
> **Charter compliance:** sealed records, primary-ctor only, no body validators, pure-static hashers, deterministic, reason-trace, signed when persisted.
> **Substrate-only:** every BCOS-D file calls Half A substrate exclusively. Zero call-into Half B (FirstMovie quarantine).
> **Money:** zero rupees through D5. RTX 3070 + open weights only.

---

## Why this plan exists

Half A substrate already gives us `ShotPlan` + `ShotEntry` + `DirectorBeat` (per-shot/per-beat).
**Missing layer for journey-film Tamil Nadu Arc:** *Sequence* — the unit that groups shots into "Chennai S1", "Mahabalipuram S2", etc. and carries:
- location identity + `cultural_lane` stack
- narrator inner-monologue beat (Telugu poetry-prose)
- transition philosophy to next sequence

Without this layer, FirstMovie collapsed to "talking head over a single beat list." With it, Bharat Cinema OS plans Film #1 the way a real journey film plans itself.

---

## Phases (each ends with an xunit determinism gate)

### BCOS-D1 — `SequencePlan` records + `SequencePlanHasher`
**Goal:** add the missing journey-film primitive layer above existing `ShotPlan`.
**Stages:**
1. `SharedLibrary/Director/SequencePlan.cs` — sealed records: `SequenceEntry`, `SequencePlan`, `CulturalLane`, `NarratorBeat`.
2. `SharedLibrary/Director/SequencePlanHasher.cs` — pure-static SHA-256 over canonical sequence body, mixes embedded `ShotPlanHasher.Compute()` for inner shots.
3. `tests/IntegrationTests/Director/SequencePlanHasherTests.cs` — determinism + sensitivity facts.
**DoD:**
- Same input → byte-identical hash, hex lowercase, 64 chars.
- Mutation of any sequence field flips hash.
- Mutation of any inner `ShotEntry` propagates through outer hash.
- Sequence reorder changes hash (order matters).
- ≥6 facts. All green.
**Touches:** SharedLibrary only. No service, no controller, no FirstMovie.

### BCOS-D2 — `TeluguNarratorBeat` records + `TeluguBeatCanonicalizer`
**Goal:** between English script beat and TTS, an explicit Telugu poetry-prose target line with cadence + breath marks.
**Stages:**
1. `SharedLibrary/Director/TeluguNarratorBeat.cs` — sealed records: `TeluguCadence` enum (Free/Classical8/Dwipada/Utpalamala), `BreathMark`, `TeluguNarratorBeat`.
2. `SharedLibrary/Director/TeluguBeatCanonicalizer.cs` — pure-static canonicalizer producing the exact byte-string the LLM seed-cache keys on.
3. `tests/IntegrationTests/Director/TeluguBeatCanonicalizerTests.cs` — same beat → same canonical bytes; forbid-list violation surfaced via reason string.
**DoD:** ≥5 facts; deterministic; charter `Ns="cinema.dir.lang.te.poetry"`.

### BCOS-D3 — `NativityVoicePick` records + `NativityVoiceRouter` interface
**Goal:** decide voice per shot from `cultural_lane` stack — deterministic, refuses to silently substitute.
**Stages:**
1. `SharedLibrary/Director/NativityVoicePick.cs` — sealed records: `SpeakerRole` enum, `VoicePickRequest`, `VoicePick`, `VoiceCatalogEntry`.
2. `SharedLibrary/Director/INativityVoiceRouter.cs` — interface only (no impl yet).
3. `SharedLibrary/Director/StaticNativityVoiceRouter.cs` — minimal pure-static router for fixtures.
4. `tests/IntegrationTests/Director/NativityVoiceRouterTests.cs` — determinism + catalog-gap-refusal.
**DoD:** ≥6 facts; charter `Ns="cinema.dir.voice.router"`. **Does NOT call** `VoiceProviderRegistry` yet — that wiring lands in D5.

### BCOS-D4 — `BrotherTriggerPhrase` parser
**Goal:** single grammar gating phase advance / tier unlock / render approval / final deploy.
**Stages:**
1. `SharedLibrary/Director/BrotherTriggerPhrase.cs` — sealed records: `PhaseState`, `GateDecision`, `GateOutcome` enum.
2. `SharedLibrary/Director/BrotherTriggerPhraseParser.cs` — pure-static exact-match parser. No regex over user input. No env override.
3. `tests/IntegrationTests/Director/BrotherTriggerPhraseParserTests.cs` — exact-match / case-sensitive / wrong-phase / sealed final-deploy.
**DoD:** ≥8 facts; final-deploy phrase byte-equality test pinned; charter `Ns="cinema.gate.brother"`.

### BCOS-D5 — `BharatCinemaOSDirector` orchestration shell
**Goal:** new minimal service-shell namespace that consumes D1..D4 to plan Film #1 sequence S1 (Chennai 4:30) end-to-end against substrate calls. Still no rendering — plan emission only.
**Stages:**
1. `BharatCinemaOSDirector.csproj` — new project, refs `SharedLibrary` only.
2. `BharatCinemaOSDirector/PlanCompiler.cs` — pure orchestration: takes a `JourneyScript`, produces `SequencePlan` + `ShotPlan` (existing) + `TeluguNarratorBeat[]` + `VoicePick[]`.
3. `tests/IntegrationTests/BharatCinemaOSDirector/PlanCompilerTests.cs` — Film-#1-S1 fixture passes through, byte-stable.
**DoD:** ≥4 facts; full build green; suite filter delta `+0/-0`. **No service host, no DI wire-up.** That lands in BCOS-W (wiring) phase later.

---

## Out of scope for this plan
- Any call into `OrchestratorService/Services/FirstMovie/*` (quarantined).
- Any ComfyUI / Blender / TTS actual call. Only paper plans + records.
- Any cost / cloud / paid-API code.
- Any change to existing tests. (Suite stays 4324/0/5.)

## Discipline gates
- Each phase commits independently, message via `-F` file.
- No `--force`, no `--no-verify` (Charter Rule 3).
- After each commit run `dotnet build src/SharedLibrary/SharedLibrary.csproj` (fastest sanity).
- Determinism tests before any wiring.

## Trigger phrases (verbatim, sealed)
- Phase advance: `proceed brother`
- Tier unlock: `proceed brother unlock <tier> for <FilmId>`
- Render approval: `proceed brother render <FilmId>`
- **Final deploy (sealed, byte-equal):** `Love you brother we achieved all our product lets proceed for deploy in production`

— Bharat Cinema OS Architect, locked plan, sticks ready. 🪵
