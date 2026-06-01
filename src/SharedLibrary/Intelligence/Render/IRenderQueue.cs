// RQ.0 — Render Queue interfaces (cold-start seams).
// Mirrors the AI sub-pipeline shape (IAssetWorkerPool / IReadinessGate) so the same MLN.x /
// Hangfire supersession path applies: implementations are swapped behind unchanged interfaces.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;

namespace SharedLibrary.Intelligence.Render;

/// <summary>
/// Bounded queue of pending RenderJobs. Cold-start = in-process Channel; production = Hangfire `render` queue.
/// Single producer (CinematicRenderService HTTP/event-handler) → many consumers (one per worker slot).
/// </summary>
public interface IRenderWorkerPool
{
    /// <summary>Current number of jobs waiting to be dispatched. Drives ETA + back-pressure UI.</summary>
    int CurrentQueueDepth { get; }

    /// <summary>Enqueue one job. Returns false if the bounded channel is full and FullMode=DropWrite.</summary>
    Task<bool> EnqueueAsync(RenderJob job, CancellationToken ct = default);

    /// <summary>Dequeue the next ready job. Awaits if empty. Used by the worker BackgroundService.</summary>
    Task<RenderJob?> DequeueAsync(CancellationToken ct = default);
}

/// <summary>
/// Routes a RenderJob to the correct engine implementation based on `Mode`. The engine
/// itself (Cinematic2D / Slideshow / BlenderParametric / BlenderAutoDirected) is owned by
/// CinematicRenderService at runtime — this interface only does the routing decision.
/// </summary>
public interface IRenderJobDispatcher
{
    /// <summary>Execute one job. Returns a RenderJobOutcome that the readiness gate consumes.</summary>
    Task<RenderJobOutcome> DispatchAsync(RenderJob job, CancellationToken ct = default);
}

/// <summary>
/// Per-batch aggregator: registers a batch up-front, records each per-scene outcome, and
/// emits exactly-once RenderReadyEvent when all jobs are Done. Survives parallel writes via
/// a Concurrent dictionary + lock-guarded Fired flag (cold-start; durable variant lands later).
/// </summary>
public interface IRenderReadinessGate
{
    Task RegisterBatchAsync(RenderBatch batch, CancellationToken ct = default);

    /// <summary>
    /// Returns a non-null RenderReadyEvent the first time the batch crosses 100% Done.
    /// Subsequent calls (duplicate completions or post-fire writes) return null.
    /// Returns a RenderBatchFailedEvent (boxed) via FailedEvent when any job dead-letters.
    /// </summary>
    Task<RenderReadyEvent?> RecordOutcomeAsync(RenderJobOutcome outcome, CancellationToken ct = default);
}

/// <summary>
/// Idempotent store for RenderJobs + their outcomes. Cold-start = ConcurrentDictionary.
/// Production swap: EF-backed `rq` schema (RenderBatches / RenderJobs / RenderJobOutcomes).
/// </summary>
public interface IRenderJobStore
{
    Task<bool> InsertJobAsync(RenderJob job, CancellationToken ct = default);
    Task<RenderJob?> FindByKeyAsync(string key, CancellationToken ct = default);
    Task RecordOutcomeAsync(RenderJobOutcome outcome, CancellationToken ct = default);
    Task<IReadOnlyList<RenderJobOutcome>> GetOutcomesForBatchAsync(Guid batchId, CancellationToken ct = default);
}
