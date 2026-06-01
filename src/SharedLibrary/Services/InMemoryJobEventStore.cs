using System.Collections.Concurrent;
using SharedLibrary.Events;
using SharedLibrary.Interfaces;

namespace SharedLibrary.Services;

/// <summary>
/// Thread-safe, in-memory implementation of <see cref="IJobEventStore"/>.
/// Intended for tests and single-process dev scenarios. Not durable.
/// </summary>
public sealed class InMemoryJobEventStore : IJobEventStore
{
    private readonly ConcurrentDictionary<Guid, List<JobEvent>> _byJob = new();
    private readonly object _lock = new();

    public Task<JobEvent> AppendAsync(
        Guid jobId,
        string type,
        string payloadJson = "",
        int? worldStateVersion = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(type)) throw new ArgumentException("type is required", nameof(type));

        lock (_lock)
        {
            var list = _byJob.GetOrAdd(jobId, _ => new List<JobEvent>());
            var seq = list.Count == 0 ? 1L : list[^1].Sequence + 1;
            var evt = new JobEvent(jobId, seq, type, DateTime.UtcNow, payloadJson ?? string.Empty, worldStateVersion);
            list.Add(evt);
            return Task.FromResult(evt);
        }
    }

    public Task<IReadOnlyList<JobEvent>> ReadAsync(Guid jobId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_byJob.TryGetValue(jobId, out var list))
                return Task.FromResult<IReadOnlyList<JobEvent>>(Array.Empty<JobEvent>());
            return Task.FromResult<IReadOnlyList<JobEvent>>(list.ToArray());
        }
    }

    public Task<long> NextSequenceAsync(Guid jobId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_byJob.TryGetValue(jobId, out var list) || list.Count == 0) return Task.FromResult(1L);
            return Task.FromResult(list[^1].Sequence + 1);
        }
    }
}
