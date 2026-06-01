// RQ.3 — In-memory render job store (cold-start). Idempotent via Key.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;

namespace SharedLibrary.Intelligence.Render;

public sealed class InMemoryRenderJobStore : IRenderJobStore
{
    private readonly ConcurrentDictionary<string, RenderJob> _jobs = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentBag<RenderJobOutcome>> _outcomes = new();

    public Task<bool> InsertJobAsync(RenderJob job, CancellationToken ct = default)
    {
        // Idempotent: first writer wins, duplicate Keys are silently swallowed.
        var inserted = _jobs.TryAdd(job.Key, job);
        return Task.FromResult(inserted);
    }

    public Task<RenderJob?> FindByKeyAsync(string key, CancellationToken ct = default)
    {
        _jobs.TryGetValue(key, out var job);
        return Task.FromResult(job);
    }

    public Task RecordOutcomeAsync(RenderJobOutcome outcome, CancellationToken ct = default)
    {
        var bag = _outcomes.GetOrAdd(outcome.BatchId, _ => new ConcurrentBag<RenderJobOutcome>());
        bag.Add(outcome);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RenderJobOutcome>> GetOutcomesForBatchAsync(Guid batchId, CancellationToken ct = default)
    {
        if (_outcomes.TryGetValue(batchId, out var bag))
            return Task.FromResult<IReadOnlyList<RenderJobOutcome>>(bag.ToArray());
        return Task.FromResult<IReadOnlyList<RenderJobOutcome>>(Array.Empty<RenderJobOutcome>());
    }
}
