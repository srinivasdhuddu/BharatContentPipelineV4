// COST.2 — InMemoryCostLedger: idempotent append + per-job aggregate (cold-start).
// Sister of InMemoryFeedbackStore (FB.2). ConcurrentDictionary for events; per-job slot
// holds a lock-protected running aggregate so reads are fast (no fold per call).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Cost.V1;
using SharedLibrary.Enums;
using SharedLibrary.Interfaces;

namespace SharedLibrary.Intelligence.Cost;

public sealed class InMemoryCostLedger : ICostLedger
{
    private readonly ConcurrentDictionary<Guid, CostEvent> _byId = new();
    private readonly ConcurrentDictionary<Guid, JobSlot> _byJob = new();

    public Task<bool> AppendAsync(CostEvent evt, CancellationToken ct = default)
    {
        if (!_byId.TryAdd(evt.EventId, evt))
            return Task.FromResult(false);

        var slot = _byJob.GetOrAdd(evt.JobId, id => new JobSlot(id));
        slot.Apply(evt);
        return Task.FromResult(true);
    }

    public Task<CostAggregate?> GetAggregateAsync(Guid jobId, CancellationToken ct = default)
        => Task.FromResult(_byJob.TryGetValue(jobId, out var slot) ? slot.Snapshot() : null);

    public Task<IReadOnlyList<CostEvent>> ListByJobAsync(Guid jobId, int take = 200, CancellationToken ct = default)
    {
        var rows = _byId.Values
            .Where(e => e.JobId == jobId)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(take)
            .ToList();
        return Task.FromResult<IReadOnlyList<CostEvent>>(rows);
    }

    /// <summary>Per-job running aggregate. Lock-protected — contention is per-job, not global.</summary>
    private sealed class JobSlot
    {
        private readonly Guid _jobId;
        private readonly object _gate = new();
        private int _total;
        private decimal _totalUsd;
        private decimal _retryUsd;
        private readonly Dictionary<CostCategory, decimal> _byCategory = new();
        private readonly Dictionary<Language, decimal> _byLanguage = new();
        private readonly Dictionary<string, decimal> _byOperation = new(StringComparer.Ordinal);
        private DateTime _lastUpdate;

        public JobSlot(Guid jobId) => _jobId = jobId;

        public void Apply(CostEvent e)
        {
            lock (_gate)
            {
                _total++;
                _totalUsd += e.AmountUsd;
                if (e.IsRetry) _retryUsd += e.AmountUsd;
                _byCategory[e.Category] = _byCategory.GetValueOrDefault(e.Category) + e.AmountUsd;
                _byLanguage[e.Language] = _byLanguage.GetValueOrDefault(e.Language) + e.AmountUsd;
                var opKey = $"{e.ServiceName}:{e.Operation}";
                _byOperation[opKey] = _byOperation.GetValueOrDefault(opKey) + e.AmountUsd;
                _lastUpdate = DateTime.UtcNow;
            }
        }

        public CostAggregate Snapshot()
        {
            lock (_gate)
            {
                return new CostAggregate(
                    _jobId,
                    _total,
                    _totalUsd,
                    _retryUsd,
                    new Dictionary<CostCategory, decimal>(_byCategory),
                    new Dictionary<Language, decimal>(_byLanguage),
                    new Dictionary<string, decimal>(_byOperation, StringComparer.Ordinal),
                    _lastUpdate);
            }
        }
    }
}
