using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Upc.V1.Consumer;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;
using SharedLibrary.Messaging.Sagas;

namespace OrchestratorService.Sagas;

// =============================================================================
//  RELI.8 placeholder — RenderHandoffSaga
//
//  Lifecycle (locked by ADR-0002 + ADR-0004):
//      AssetReady → ConsumePerformancePlan → RenderStarted →
//      (RenderCompleted | RenderFailed) → VideoLabReady
//
//  Phase A sub-step A.5 (V6p) wires the ConsumePerformancePlan step:
//  the saga now invokes PerformancePlanConsumerService BEFORE any
//  render leg can run, enforcing AIM Law 4 at the orchestrator
//  boundary. Tampered plans cause StepAsync to throw with namespaced
//  reason "upc.plan.consumer|signature-invalid". The verified plan's
//  hash + the dispatch plan's hash are persisted on the state.
//
//  RM.6 (RenderModePlanner) and VL.0 (Video Lab ingest) outbox
//  emission remain RM.6's territory and stay deferred. This step
//  is therefore invocable + verifiable but does not emit any
//  outbox messages yet.
// =============================================================================

public sealed class RenderHandoffState
{
    public Guid JobId { get; set; }
    public bool AssetsReady { get; set; }
    public bool PlanConsumed { get; set; }
    public string? PlanHashBlake2b { get; set; }
    public string? DispatchPlanHashBlake2b { get; set; }
    public bool RenderStarted { get; set; }
    public bool RenderCompleted { get; set; }
    public bool RenderFailed { get; set; }
    public string? FailureReason { get; set; }
    public bool VideoLabReady { get; set; }
}

/// <summary>
/// Trigger carrying a signed PerformancePlan into the saga. Charter
/// triple is passed in-process; never serialised. The saga's
/// ConsumePerformancePlan step verifies + projects the plan.
/// </summary>
public sealed record ConsumePerformancePlanTrigger(
    UpcPerformancePlanReceipt SignedPlan,
    BigInteger D,
    BigInteger E,
    BigInteger N);

public sealed class RenderHandoffSaga : ISaga<RenderHandoffState>
{
    public string SagaType => "RenderHandoff";

    public Task<SagaStepResult<RenderHandoffState>> StepAsync(
        RenderHandoffState current, object trigger, CancellationToken ct)
    {
        if (trigger is ConsumePerformancePlanTrigger plan)
        {
            // AIM Law 4 enforcement at saga boundary. Throws with
            // reason "upc.plan.consumer|signature-invalid" on tamper.
            RenderDispatchPlan dispatch = PerformancePlanConsumerService.Consume(
                plan.SignedPlan, plan.D, plan.E, plan.N);

            current.PlanConsumed = true;
            current.PlanHashBlake2b = plan.SignedPlan.PlanHashBlake2b;
            current.DispatchPlanHashBlake2b = dispatch.DispatchHashBlake2b;

            // RM.6 will emit outbox messages here.
            return Task.FromResult(new SagaStepResult<RenderHandoffState>(
                current, Array.Empty<OutboxMessage>()));
        }

        // Legacy / non-plan triggers: unchanged stub behaviour. Real
        // wiring happens at RM.6.
        return Task.FromResult(new SagaStepResult<RenderHandoffState>(
            current, Array.Empty<OutboxMessage>()));
    }
}
