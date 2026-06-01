# TASK — Stream 6 · Acoustic / Music (IP-sovereign)

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 6](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Music.V1` + JUCE / SuperCollider / Faust / STK backends |
| Phase | D |
| % complete | **0 %** ([BgmService](../BgmService/About.md) uses tracker placement; procedural ESP stack absent) |
| Verdict | **NOT ACHIEVED** |

## What AIM says is owed

- `MotifEngine`, `HarmonicEngine`, `ScaleModulation` — pure-static derivers.
- Adaptive BGM synthesis driven by `PerformancePlan` beat list.
- **JUCE C++** realtime DSP integration.
- **SuperCollider** scriptable sound architecture.
- **Faust DSP** for advanced filters.
- **STK** for physical instrument simulation.
- No SaaS in critical path (Charter Law 6).

## What code shows today

- `BgmService/` places pre-existing tracker / Pixabay tracks against beats — **not procedural synthesis**.
- E38 ESP listed as scaffolded only (signature + record, no engine) in `08_HONEST_STATE.md` §3.
- No JUCE / SuperCollider / Faust / STK bridge code.

## Acceptance criteria

- `MotifEngine`, `HarmonicEngine`, `ScaleModulation` are pure-static, deterministic, return signed records.
- At least one synth backend (suggested: SuperCollider first — scriptable, no compile chain) wired through a deterministic sidecar that consumes a signed `MusicPlan`.
- `MusicPlan` is sealed, signed, canonical-JSON, derived from `PerformancePlan`.
- Reason-trace `Ns = "runtime.music.v1.<engine>"`.
- Charter Law 6 honoured: zero external paid API in synthesis critical path.

## Gate

- Determinism: same `MusicPlan` → identical .wav Blake2b (modulo float-rounding tolerance documented in test).
- Replay: signed `MusicPlan` re-renders byte-identical at later date.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `assets/bgm/motifs/README.md` (kept in-repo), `SIL_Research/06_ENGINE_4_SOUL_RHYTHM.md`, `_moved/src/CinemaOSResearch/ResearchCinemaOS{1..7}.extracted.txt` (music sections).
