using System;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Messaging.Sagas;

/// <summary>
/// Saga primitive — long-running workflow with persisted state.  Locked by RELI.6.
/// Concrete sagas live in their owning service (e.g. <c>AssetReadinessSaga</c> in
/// <c>AssetIntelligenceService</c>).  The coordinator persists transitions atomically
/// (state row + outbox row in the same SQL transaction).
/// </summary>
public interface ISaga<TState> where TState : class
{
    /// <summary>Saga type discriminator (used as <c>saga.SagaInstances.SagaType</c>).</summary>
    string SagaType { get; }

    /// <summary>Apply an inbound event and return the new state + messages-to-publish.</summary>
    Task<SagaStepResult<TState>> StepAsync(TState current, object trigger, CancellationToken ct);
}

public sealed record SagaStepResult<TState>(
    TState NextState,
    IReadOnlyList<OutboxMessage> Outbox,
    bool Completed = false);

public sealed record OutboxMessage(
    string Exchange,
    string RoutingKey,
    object Payload,
    Guid CorrelationId,
    Guid CausationId,
    int SchemaVersion = 1);
