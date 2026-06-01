// VL.2 — In-memory timeline snapshot store (cold-start). Append-only, parent-pointer DAG.
// Production swap = EF-backed `vlab.TimelineSnapshots` (full RenderIrJson column) inside VideoLabService.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed class InMemoryTimelineSnapshotStore : ITimelineSnapshotStore
{
    private readonly ConcurrentDictionary<Guid, TimelineSnapshot> _byId = new();

    public Task InsertAsync(TimelineSnapshot snapshot, CancellationToken ct = default)
    {
        // Append-only: TryAdd; duplicate snapshot ids are silently swallowed (idempotency).
        _byId.TryAdd(snapshot.SnapshotId, snapshot);
        return Task.CompletedTask;
    }

    public Task<TimelineSnapshot?> FindAsync(Guid snapshotId, CancellationToken ct = default)
    {
        _byId.TryGetValue(snapshotId, out var snap);
        return Task.FromResult(snap);
    }

    public Task<IReadOnlyList<TimelineSnapshot>> ListByJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var rows = _byId.Values
            .Where(s => s.JobId == jobId)
            .OrderBy(s => s.CreatedAtUtc)
            .ToArray();
        return Task.FromResult<IReadOnlyList<TimelineSnapshot>>(rows);
    }
}
