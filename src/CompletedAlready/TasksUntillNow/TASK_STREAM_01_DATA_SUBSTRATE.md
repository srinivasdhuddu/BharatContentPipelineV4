# TASK — Stream 1 · Cinema-OS Data Substrate

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 1](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `SharedLibrary.Intelligence.Cinema.V1` |
| Phase | B |
| % complete | **0 %** |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- `EmotionTensor` record (8 axes, Blake2b lineage). *(Note: ENS tensor exists; this is the canonical Cinema-V1 wrapping.)*
- `StoryCategory` enum (T1–T13) typed.
- `NativityLane` enum (17 lanes) typed.
- `OutputFormat` enum (F0–F30) typed.
- `DimensionalStyle` enum typed.
- `PerformanceContractTag` (Slideshow vs RealPerformance).
- `CinemaOsRequest` signed record (canonical JSON + Blake2b + RSA sign+verify per Charter Law 9).
- Cross-wire **A1–A5 Phase-A render legs** to consume the signed `CinemaOsRequest`.

## What code shows today

- E34 ENS tensor shipped; A1–A5 render legs shipped with honest fallback + signed `PhaseASmokeBundle`.
- Charter signing chassis available (`SharedLibrary` Blake2b + RSA + canonical-JSON).
- None of the enums above are typed; A1–A5 consume ad-hoc payloads, not `CinemaOsRequest`.

## Acceptance criteria

- All 5 enums compile in `SharedLibrary.Intelligence.Cinema.V1`.
- `CinemaOsRequest` record is sealed, primary-ctor, signed + verifiable with RSA fixture triple `D=2753, E=17, N=3233`.
- Determinism test: same `(StoryCategory, NativityLane, EmotionTensor, OutputFormat, DimensionalStyle, Seed)` → byte-identical `CinemaOsRequest` canonical JSON + identical Blake2b.
- A1–A5 smoke gate stays green with new request type.
- Reason-trace `Ns = "cinema.v1.request"` echoed in every Reason string.

## Gate

- xUnit suite under charter filter `FullyQualifiedName!~Live&FullyQualifiedName!~E2E&FullyQualifiedName!~LiveService` stays green.
- New tests: enum exhaustiveness, request round-trip, signed-verify, lineage hash determinism.
- Playwright phase gate authored before merge (Charter Law 8).

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — primarily research memos under `_moved/src/MyBrotherMemory/`, `_moved/src/MyBrothersRealHelp/BharatCinemaOS/`, `_moved/docs/Cinematic OS Development.*`, `SIL_Research/02_SIL_ARCHITECTURE.md`.
