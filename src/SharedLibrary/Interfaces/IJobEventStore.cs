using SharedLibrary.Events;

namespace SharedLibrary.Interfaces;

/// <summary>
/// Append-only store for <see cref="JobEvent"/>s. Backs the V3.1 event-sourced orchestrator.
///
/// Contract:
///   * <see cref="AppendAsync"/> assigns a monotonic per-job <c>Sequence</c> and returns the stamped event.
///   * Events are never updated or deleted.
///   * <see cref="ReadAsync"/> returns events ordered by Sequence ascending.
///   * Implementations must be safe for concurrent appends against different JobIds.
///   * Concurrent appends against the same JobId may race on Sequence; implementations
///     MUST enforce uniqueness on (JobId, Sequence) and may retry internally.
/// </summary>
public interface IJobEventStore
{
    /// <summary>
    /// Append a new event. The store assigns the next Sequence and the current UTC timestamp.
    /// </summary>
    Task<JobEvent> AppendAsync(
        Guid jobId,
        string type,
        string payloadJson = "",
        int? worldStateVersion = null,
        CancellationToken ct = default);

    /// <summary>Read all events for a job, ordered by Sequence ascending.</summary>
    Task<IReadOnlyList<JobEvent>> ReadAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>Return the next sequence number that would be assigned for a job.</summary>
    Task<long> NextSequenceAsync(Guid jobId, CancellationToken ct = default);
}
