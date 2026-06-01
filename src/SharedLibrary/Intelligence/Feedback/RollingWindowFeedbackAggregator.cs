// FB.2 — RollingWindowFeedbackAggregator (cold-start).
// Maintains last-N events per (TargetType, TargetKey) and recomputes the aggregate on each
// Apply. N is bounded so memory stays flat; ListWorstAsync reads the live aggregate map.
//
// Production swap: Redis sorted-sets keyed on TargetKey, with a Hangfire roll-up job.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;

namespace SharedLibrary.Intelligence.Feedback;

public sealed class RollingWindowFeedbackAggregator : IFeedbackAggregator
{
    private readonly int _windowSize;
    private readonly ConcurrentDictionary<string, AggSlot> _slots = new(StringComparer.Ordinal);

    public RollingWindowFeedbackAggregator(int windowSize = 200)
    {
        if (windowSize <= 0) throw new ArgumentOutOfRangeException(nameof(windowSize));
        _windowSize = windowSize;
    }

    public Task<FeedbackAggregate> ApplyAsync(FeedbackEvent evt, CancellationToken ct = default)
    {
        var key = MakeKey(evt.TargetType, evt.TargetKey);
        var slot = _slots.GetOrAdd(key, _ => new AggSlot(evt.TargetType, evt.TargetKey, _windowSize));
        var agg = slot.Apply(evt);
        return Task.FromResult(agg);
    }

    public Task<FeedbackAggregate?> GetAsync(string targetType, string targetKey, CancellationToken ct = default)
    {
        var key = MakeKey(targetType, targetKey);
        return Task.FromResult(_slots.TryGetValue(key, out var slot) ? slot.Snapshot() : null);
    }

    public Task<IReadOnlyList<FeedbackAggregate>> ListWorstAsync(
        string targetType, int take = 20, CancellationToken ct = default)
    {
        var rows = _slots.Values
            .Where(s => string.Equals(s.TargetType, targetType, StringComparison.Ordinal))
            .Select(s => s.Snapshot())
            .Where(a => a.AcceptRate.HasValue)
            .OrderBy(a => a.AcceptRate!.Value)
            .Take(take)
            .ToList();
        return Task.FromResult<IReadOnlyList<FeedbackAggregate>>(rows);
    }

    private static string MakeKey(string type, string key) => $"{type}::{key}";

    /// <summary>Per-target rolling slot. Lock-protected — concurrency contention is per-target.</summary>
    private sealed class AggSlot
    {
        public string TargetType { get; }
        public string TargetKey { get; }
        private readonly int _capacity;
        private readonly Queue<FeedbackEvent> _window;
        private readonly object _gate = new();

        public AggSlot(string targetType, string targetKey, int capacity)
        {
            TargetType = targetType;
            TargetKey = targetKey;
            _capacity = capacity;
            _window = new Queue<FeedbackEvent>(capacity);
        }

        public FeedbackAggregate Apply(FeedbackEvent evt)
        {
            lock (_gate)
            {
                _window.Enqueue(evt);
                while (_window.Count > _capacity) _window.Dequeue();
                return ComputeLocked(DateTime.UtcNow);
            }
        }

        public FeedbackAggregate Snapshot()
        {
            lock (_gate) return ComputeLocked(DateTime.UtcNow);
        }

        private FeedbackAggregate ComputeLocked(DateTime now)
        {
            int total = _window.Count;
            int accepts = 0, rejects = 0, edits = 0;
            double scoreSum = 0; int scoreCount = 0;
            foreach (var e in _window)
            {
                switch (e.Kind)
                {
                    case FeedbackKind.AssetAccepted:
                    case FeedbackKind.RenderApproved:
                        accepts++; break;
                    case FeedbackKind.AssetRejected:
                    case FeedbackKind.RenderRejected:
                        rejects++; break;
                    case FeedbackKind.UserEdit:
                        edits++; break;
                    case FeedbackKind.QualityScore:
                        if (e.Score is double s) { scoreSum += s; scoreCount++; }
                        break;
                }
            }
            double? mean = scoreCount > 0 ? scoreSum / scoreCount : null;
            double? acceptRate = (accepts + rejects) > 0
                ? (double)accepts / (accepts + rejects)
                : null;
            return new FeedbackAggregate(
                TargetType, TargetKey, total, accepts, rejects, edits, mean, acceptRate, now);
        }
    }
}
