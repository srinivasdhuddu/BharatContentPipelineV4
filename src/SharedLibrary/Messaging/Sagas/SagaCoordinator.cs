using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace SharedLibrary.Messaging.Sagas;

/// <summary>
/// Coordinates a single saga step:
///   1. Load instance from <c>saga.SagaInstances</c> (or create new).
///   2. Invoke <see cref="ISaga{TState}.StepAsync"/>.
///   3. Persist new state + outbox rows in ONE SQL transaction (transactional outbox).
///   4. Outbox dispatcher (separate background service) publishes to RabbitMQ.
///
/// This class is intentionally minimal — concrete persistence + outbox dispatch live in
/// each owning service (<c>AssetIntelligenceService.Sagas</c>, etc.) so a saga's storage
/// is co-located with its bounded context (ADR-0001).
/// </summary>
public abstract class SagaCoordinator<TState> where TState : class, new()
{
    protected readonly ISaga<TState> Saga;
    protected readonly ILogger Logger;

    protected SagaCoordinator(ISaga<TState> saga, ILogger logger)
    {
        Saga = saga;
        Logger = logger;
    }

    public async Task<SagaStepResult<TState>> ExecuteAsync(
        Guid correlationId, object trigger, CancellationToken ct)
    {
        var current = await LoadStateAsync(correlationId, ct) ?? new TState();
        var result = await Saga.StepAsync(current, trigger, ct);
        await PersistAsync(correlationId, result, ct);
        Logger.LogInformation("Saga {Type} step ok corr={Corr} completed={Done} outbox={Count}",
            Saga.SagaType, correlationId, result.Completed, result.Outbox.Count);
        return result;
    }

    protected abstract Task<TState?> LoadStateAsync(Guid correlationId, CancellationToken ct);
    protected abstract Task PersistAsync(Guid correlationId, SagaStepResult<TState> result, CancellationToken ct);
}
