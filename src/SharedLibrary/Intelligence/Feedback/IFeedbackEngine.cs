// FB.1 — Feedback Loop interfaces (cold-start seams).
// Mirrors the AI/RQ shape so the production swap (EF-backed store + Kafka-style aggregator)
// drops in behind unchanged interfaces.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;

namespace SharedLibrary.Intelligence.Feedback;

/// <summary>
/// Idempotent append-only store of FeedbackEvents.
/// Cold-start = ConcurrentDictionary keyed on EventId.
/// Production swap: EF-backed `fb` schema (FeedbackEvents table) + Hangfire archiver.
/// </summary>
public interface IFeedbackStore
{
    /// <summary>Returns true if newly inserted; false if EventId already present (idempotent).</summary>
    Task<bool> AppendAsync(FeedbackEvent evt, CancellationToken ct = default);

    Task<FeedbackEvent?> FindByIdAsync(Guid eventId, CancellationToken ct = default);

    /// <summary>Newest-first stream of events for a given (TargetType, TargetKey) pair.</summary>
    Task<IReadOnlyList<FeedbackEvent>> ListByTargetAsync(
        string targetType, string targetKey, int take = 100, CancellationToken ct = default);

    /// <summary>All events for a job (for tracker UI + MLN.x training extraction).</summary>
    Task<IReadOnlyList<FeedbackEvent>> ListByJobAsync(Guid jobId, CancellationToken ct = default);
}

/// <summary>
/// Maintains rolling-window <see cref="FeedbackAggregate"/> per (TargetType, TargetKey).
/// Cold-start = in-memory last-N window. Production swap: Redis sorted-sets / TimescaleDB.
/// </summary>
public interface IFeedbackAggregator
{
    /// <summary>Fold a new event into the aggregate. Must be safe under concurrent calls.</summary>
    Task<FeedbackAggregate> ApplyAsync(FeedbackEvent evt, CancellationToken ct = default);

    /// <summary>Read the current aggregate (or null if no events yet).</summary>
    Task<FeedbackAggregate?> GetAsync(string targetType, string targetKey, CancellationToken ct = default);

    /// <summary>List the top-N targets by AcceptRate (asc) — drives the QG quality gate.</summary>
    Task<IReadOnlyList<FeedbackAggregate>> ListWorstAsync(
        string targetType, int take = 20, CancellationToken ct = default);
}

/// <summary>
/// High-level façade composing store + aggregator + bus emit. This is what Lab services and
/// auto-judges call. The cold-start <c>HeuristicFeedbackEngine</c> wires the three concerns
/// together; production swap can split into separate write/aggregate paths if needed.
/// </summary>
public interface IFeedbackEngine
{
    /// <summary>
    /// Idempotent record. Returns the updated aggregate if the event was newly inserted,
    /// or null if the EventId was a duplicate.
    /// </summary>
    Task<FeedbackAggregate?> RecordAsync(FeedbackEvent evt, CancellationToken ct = default);
}
