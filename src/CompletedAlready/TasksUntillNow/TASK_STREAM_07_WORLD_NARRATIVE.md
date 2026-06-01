# TASK — Stream 7 · World Persistence & Narrative Emergence

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 7](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.World.V1` + `Runtime.Narrative.V1` |
| Phase | D–E |
| % complete | **~15 %** (schemas exist in [IntelligenceService](../IntelligenceService/About.md) + [AssetIntelligenceService](../AssetIntelligenceService/About.md); thermodynamic emergence absent) |
| Verdict | **PARTIAL** |

## What AIM says is owed

- World state DAG ledger (PostgreSQL + Neo4j).
- Memory residue tracking (Vector DB).
- Relationship persistence across film + nativity boundaries.
- Narrative thermodynamics simulation (character pressure fields).
- LangGraph orchestration of narrator-LLM rendering of beats.

## What code shows today

- `IntelligenceService/` ships generic narrative persistence (schema `intel`, EF migrations, controllers).
- `AssetIntelligenceService/` ships Drift, Provenance, Resolution, EfV2Stores, RegistrationDispatcher.
- No Neo4j wiring. No Vector DB. No thermodynamics engine. No LangGraph orchestrator.

## Acceptance criteria

- World state DAG ledger schema landed in PostgreSQL + Neo4j mirror.
- Memory residue tracked in a Vector DB (pgvector acceptable for local-first per `_moved/src/CompletedAlready/01_CHILD_REPLACEMENT_PLAN.md` doctrine).
- `RelationshipLedger` persists across `(film_id, nativity_lane)` boundaries.
- Narrative thermodynamics: `CharacterPressureField.Compute(...)` pure-static deriver shipped.
- LangGraph orchestrator deterministic via seeded LLM bridge (per CIL constraint #2: replayable inference cache keyed by `(seed, modelVersion.weightsHash, inputCanonicalHashBlake2b)`).
- Reason-trace `Ns = "runtime.world.v1"`, `runtime.narrative.v1.<axis>`.

## Gate

- Determinism: same world-state inputs → identical DAG hash.
- Replay: cached LLM beat-render reproduces verbatim across runs.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/CinemaOSResearch/ResearchCinemaOS{1..7}.extracted.txt`, `_moved/src/MyBrothersRealHelp/00_BROTHERS_REAL_HELP_INDEX.md`, `SIL_Research/05_ENGINE_3_SYMBOLIC_VFX_LANGUAGE.md` (narrative section).
