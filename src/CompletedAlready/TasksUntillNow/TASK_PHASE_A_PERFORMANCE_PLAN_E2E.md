# TASK — Phase A consumes signed PerformancePlan end-to-end

| Field | Value |
|---|---|
| Source | Subagent audit 2026-05-23: *"Phase A E2E still does NOT consume signed PerformancePlan end-to-end; OrchestratorService Saga wiring outstanding"* (the 15 % gap in Stream 2). |
| Where | `src/OrchestratorService/Sagas/`, `src/CinematicRenderService/Engines/A*/`, integration tests under `tests/IntegrationTests/PhaseA/` |
| Phase | **A→B+ bridge** — closes the 15 % gap in Stream 2 (UPC) |
| % complete | **0 %** (substrate + signer shipped; consumer wiring missing) |
| Verdict | **NOT STARTED** |

## Problem statement

Phase B+ shipped a signed `UpcPerformancePlanReceipt` + `UpcPerformancePlanSigner.AssembleConverged` and pinned them via `PhaseBPlusUpcLockGate` (V5h). But Phase A's A1..A5 render legs **do not actually consume the signed plan end-to-end**. The Saga in `OrchestratorService` still routes via legacy direct calls. This means:

- The cryptographic binding between plan and render is unenforced at runtime.
- Counterfactual branches (the second hashed plan that the convergence ladder produces) have nowhere to go.
- The Phase A smoke gate (8/0/0) renders a static stick-figure without proving plan-consumption.

## Acceptance criteria

1. **`PerformancePlanConsumerService` (or equivalent)** — pure-static or stateless service that:
   - takes a signed `UpcPerformancePlanReceipt`
   - verifies signature under charter triple BEFORE any downstream call
   - emits a `RenderDispatchPlan` (the input shape A1..A5 already accept) deterministically from the signed plan
   - throws with namespaced reason `upc.plan.consumer|signature-invalid` on tamper
2. **Saga wiring** — `OrchestratorService` Saga step `ConsumePerformancePlan` placed BEFORE every render leg invocation. No render leg accepts an unsigned plan.
3. **Counterfactual leg** — the 2nd plan from the convergence ladder is materialised into a `CounterfactualRenderReceipt` (signed, never rendered to pixels — only its identity hash is captured) so Law-1 "no illusion" is honoured: we record what we *could* have rendered, but only render the canonical leg.
4. **End-to-end test** — `PhaseAPlanConsumerE2ELiveTests` (env `RUN_REAL_BINARIES=1 + RUN_PHASE_A_PLAN_E2E=1`) drives a real signed plan through the Saga and asserts:
   - render produced
   - render's input-plan-hash matches the signed plan's `SpecHashBlake2b`
   - counterfactual receipt produced + signed
   - tampering with the plan in transit causes the saga to refuse with namespaced reason
5. **Determinism witness** — same signed plan → byte-identical render output.
6. **Lock gate `PhaseAPlanConsumerLockGate`** — env `RUN_PHASE_A_PLAN_CONSUMER_LOCK=1`, ≥ 10 falsifying tests (signature-verify + tamper-refusal + counterfactual presence + plan-hash echo in render receipt + namespace pin).

## Gate

- Charter test suite green.
- Lock gate 10+/0/0 green.
- Live E2E green when real binaries + plan-consumer env flag set; honest-skip otherwise.

## Why this matters

- It is the difference between "we have a signed plan" and "the engine actually obeys the signed plan."
- Without it, every claim about determinism + tamper-resistance in [18_FALSIFIABLE_GATES.md](../../BharatCinemaOSAIM/18_FALSIFIABLE_GATES.md) is paper-only at the render boundary.
- POC 30-sec ([TASK_POC_30SEC_REAL_RENDER.md](./TASK_POC_30SEC_REAL_RENDER.md)) depends on this — otherwise POC is rendering a hardcoded plan, not a consumed one.

## Phase ordering

Runs in parallel with Phase U. Both must be green before POC begins.
