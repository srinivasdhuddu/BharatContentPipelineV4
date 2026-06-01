// RQ.4 — In-process render readiness gate (cold-start).
// Sister of InProcessReadinessGate (AI.7). Lock-guarded `Fired` flag → exactly-once
// RenderReadyEvent per batch. Durable variant (SQL `rq.RenderBatchOutbox`) lands at RQ.x+.
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;

namespace SharedLibrary.Intelligence.Render;

public sealed class InProcessRenderReadinessGate : IRenderReadinessGate
{
    private sealed class Tracker
    {
        public RenderBatch Batch = default!;
        public ConcurrentDictionary<string, RenderJobStatus> Outcomes = new();
        public int Fired; // 0 = not fired, 1 = fired (Interlocked-guarded)
    }

    private readonly ConcurrentDictionary<Guid, Tracker> _byBatch = new();

    public Task RegisterBatchAsync(RenderBatch batch, CancellationToken ct = default)
    {
        _byBatch[batch.BatchId] = new Tracker { Batch = batch };
        return Task.CompletedTask;
    }

    public Task<RenderReadyEvent?> RecordOutcomeAsync(RenderJobOutcome outcome, CancellationToken ct = default)
    {
        if (!_byBatch.TryGetValue(outcome.BatchId, out var tracker))
            return Task.FromResult<RenderReadyEvent?>(null); // unknown batch — no-op

        tracker.Outcomes[outcome.Key] = outcome.Status;

        // Need every job to be Done OR Failed (Failed still counts as resolved — orchestrator decides).
        // DeadLettered means we must not fire — caller should publish RenderBatchFailedEvent instead.
        if (outcome.Status == RenderJobStatus.DeadLettered)
            return Task.FromResult<RenderReadyEvent?>(null);

        if (tracker.Outcomes.Count < tracker.Batch.TotalJobs)
            return Task.FromResult<RenderReadyEvent?>(null);

        // All jobs resolved — fire exactly once.
        if (Interlocked.Exchange(ref tracker.Fired, 1) != 0)
            return Task.FromResult<RenderReadyEvent?>(null);

        var successful = 0;
        var failed = 0;
        foreach (var status in tracker.Outcomes.Values)
        {
            if (status == RenderJobStatus.Done) successful++;
            else if (status == RenderJobStatus.Failed) failed++;
        }

        var evt = new RenderReadyEvent(
            JobId: tracker.Batch.JobId,
            BatchId: tracker.Batch.BatchId,
            TotalJobs: tracker.Batch.TotalJobs,
            SuccessfulJobs: successful,
            FailedJobs: failed,
            ReadyAtUtc: DateTime.UtcNow);

        return Task.FromResult<RenderReadyEvent?>(evt);
    }
}
