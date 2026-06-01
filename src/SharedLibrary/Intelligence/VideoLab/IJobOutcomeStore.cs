// VL.cog.feedback — Phase H: Outcome Persistence (Loop Closure runtime).
//
// Bridges the pure RenderOutcomeJournal (projection) with real persistence
// so the cognitive plane can BE TAUGHT BY production. Two facts pinned:
//
//   1. SHAPE — the store is the only place that writes JobOutcomeRecord.
//      Every render-completion handler calls AppendAsync exactly once per
//      job. Idempotency (best-effort dedupe by JobId) lives in the impl.
//
//   2. CACHE — GetCachedPriorsAsync MUST be O(1) on the hot path. The
//      JobCognitiveOrchestrator hits this on every plan request, so the
//      backing store refreshes the projection on a timer (typically 60s)
//      and serves the snapshot from memory between refreshes.
//
// Locked properties (test-pinned):
//
//   • LOOKBACK SEMANTICS — LoadRecentAsync(lookback) returns ONLY records
//     with CompletedAtUtc >= (now - lookback). Pure, no clock surprises.
//   • CACHE COHERENCY — AppendAsync does NOT invalidate the cache. The
//     cache is owned by the refresher hosted service; readers always see
//     the most recent successful refresh, never a half-built projection.
//   • COLD-START — until the first refresh completes, GetCachedPriorsAsync
//     returns the neutral RenderOutcomePriors (TotalSampleCount=0). This
//     keeps the orchestrator on the byte-identical cold-start path.
//   • THREAD-SAFE — concurrent AppendAsync calls must be safe. EF impl
//     relies on per-scope DbContext; in-memory impl uses a lock.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// The persistence + caching seam for the cognitive plane's learning loop.
/// Every render-completion handler appends; the orchestrator reads cached
/// priors on every plan call.
/// </summary>
public interface IJobOutcomeStore
{
    /// <summary>
    /// Append one outcome to the journal. Idempotent on JobId — repeated
    /// appends for the same JobId overwrite the latest entry rather than
    /// duplicating it (re-deliveries from RabbitMQ are common).
    /// </summary>
    Task AppendAsync(JobOutcomeRecord record, CancellationToken ct = default);

    /// <summary>
    /// Load all records completed within the lookback window, ordered by
    /// CompletedAtUtc ascending. Used by the priors refresher to project
    /// fresh <see cref="RenderOutcomePriors"/>.
    /// </summary>
    Task<IReadOnlyList<JobOutcomeRecord>> LoadRecentAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default);

    /// <summary>
    /// O(1) read of the cached priors. Returns the neutral cold-start prior
    /// (TotalSampleCount=0, GeneratedAtUtc=DateTimeOffset.MinValue) until
    /// the first refresh completes.
    /// </summary>
    RenderOutcomePriors GetCachedPriors();

    /// <summary>
    /// Re-project priors from persistence and atomically swap into the cache.
    /// Called by the hosted refresher on a timer; safe to call manually for
    /// tests / forced refresh after a high-stakes append.
    /// </summary>
    Task RefreshCacheAsync(
        TimeSpan lookback,
        DateTimeOffset asOfUtc,
        CancellationToken ct = default);
}
