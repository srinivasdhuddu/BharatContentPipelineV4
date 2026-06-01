# TASK — Stream 8 · Reflective Critique & Policy

| Field | Value |
|---|---|
| AIM ref | [`11_REMAINING_WORK.md` §Stream 8](../../BharatCinemaOSAIM/11_REMAINING_WORK.md) |
| Honest state | [`08_HONEST_STATE.md` §4](../../BharatCinemaOSAIM/08_HONEST_STATE.md) |
| Where | `Runtime.Reflection.V1` + `Runtime.Policy.V1` |
| Phase | E |
| % complete | **~10 %** ([ValidationService](../ValidationService/About.md) ships 6-scorer suite; Audience Twin + regeneration absent) |
| Verdict | **PARTIAL** |

## What AIM says is owed

- Reflection layer:
  - Emotional QA (scorer suite already shipped — keep).
  - **Audience simulation** (Audience Twin model).
  - Counterfactual A/B scoring.
  - Regeneration loop (reflection → re-compile → re-render).
- Policy kernel (hard constraints per `StoryCategory × Audience`).
- Engagement orchestration across policy packs.

## What code shows today

- `ValidationService/` ships 6 real scorers (Aesthetic, Brisque, Clip, InsightFace, PerceptualHash, SyncNet).
- E51 CRC (Cinematic Reflective Critique) listed as scaffolded only.
- No Audience Twin. No counterfactual A/B. No regeneration loop. No policy kernel as a typed module.

## Acceptance criteria

- `AudienceTwin` is a sealed record with at least 5 audience archetypes per `NativityLane`.
- `Reflection.Evaluate(PerformancePlan, RenderOutput) → ReflectionReport` (signed).
- `CounterfactualAB.Compare(planA, planB) → ABReport`.
- Regeneration loop has hard iteration cap + monotonic-improvement guard (Charter Law 12 — truthful verdicts; do not regenerate forever).
- `PolicyKernel.Resolve(StoryCategory, Audience, CinemaOsRequest) → PolicyConstraints` pure-static + signed.
- Reason-trace `Ns = "runtime.reflection.v1"`, `runtime.policy.v1"`.
- CIL constraint #3 honoured: counterfactual on every output.

## Gate

- Determinism: same `(plan, render)` → identical `ReflectionReport` hash.
- Regression: pre-existing 6-scorer suite stays green; new scorers are additive.
- Playwright phase gate.

## Source documents this task absorbed

See [`AUDIT_VERDICT_LEDGER.md`](./AUDIT_VERDICT_LEDGER.md) — `_moved/src/MyBrothersRealHelp/13_FALSIFIABLE_GATES.md`, `_moved/src/MyBrothersRealHelp/19_OS_AS_EDITOR_ROLE.md`, `_moved/docs/NewUpdateFromCritic.*`, `SIL_Research/08_ENGINE_6_CINEMATIC_DISCOVERY.md`.
