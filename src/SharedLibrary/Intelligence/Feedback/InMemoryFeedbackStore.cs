// FB.2 — InMemoryFeedbackStore (cold-start; sister of InMemoryRenderJobStore).
// ConcurrentDictionary keyed on EventId for idempotent appends.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;

namespace SharedLibrary.Intelligence.Feedback;

public sealed class InMemoryFeedbackStore : IFeedbackStore
{
    private readonly ConcurrentDictionary<Guid, FeedbackEvent> _byId = new();

    public Task<bool> AppendAsync(FeedbackEvent evt, CancellationToken ct = default)
        => Task.FromResult(_byId.TryAdd(evt.EventId, evt));

    public Task<FeedbackEvent?> FindByIdAsync(Guid eventId, CancellationToken ct = default)
        => Task.FromResult(_byId.TryGetValue(eventId, out var e) ? e : null);

    public Task<IReadOnlyList<FeedbackEvent>> ListByTargetAsync(
        string targetType, string targetKey, int take = 100, CancellationToken ct = default)
    {
        var rows = _byId.Values
            .Where(e => string.Equals(e.TargetType, targetType, StringComparison.Ordinal)
                     && string.Equals(e.TargetKey, targetKey, StringComparison.Ordinal))
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(take)
            .ToList();
        return Task.FromResult<IReadOnlyList<FeedbackEvent>>(rows);
    }

    public Task<IReadOnlyList<FeedbackEvent>> ListByJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var rows = _byId.Values
            .Where(e => e.JobId == jobId)
            .OrderBy(e => e.CreatedAtUtc)
            .ToList();
        return Task.FromResult<IReadOnlyList<FeedbackEvent>>(rows);
    }
}
