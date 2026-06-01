// RQ.9 — In-process closed-loop smoke for the cold-start render queue triad.
// Exercises InMemoryRenderWorkerPool + InMemoryRenderJobStore + InProcessRenderReadinessGate
// directly against the SharedLibrary contract types (no service-collection lift, no bus).
// Sister of the Scenario A/B/C/D operator runbook in `docs/runbooks/RQ_SMOKE_RUNBOOK.md`.
//
// What this proves:
//   1. 15-outcome happy path → gate fires exactly once with SuccessfulJobs=15, FailedJobs=0.
//   2. Duplicate outcome on a fired batch → gate returns null (Interlocked.Exchange latch).
//   3. DeadLettered short-circuits the gate (caller publishes RenderBatchFailedEvent instead).
//   4. Mixed Done + Failed (no DLQ) → gate fires with FailedJobs > 0 → worker's
//      `if (readyEvent.FailedJobs > 0)` decision branch publishes RenderBatchFailedEvent.
//   5. Store idempotency: duplicate InsertJobAsync returns false.
//   6. Pool FIFO + queue depth: enqueue 3 → depth=3, dequeue 3 → depth=0, in order.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.Render;
using Xunit;

namespace IntegrationTests;

public sealed class RenderQueueClosedLoopSmokeTests
{
    private static RenderJob NewJob(Guid jobId, Guid batchId, string language, int scene)
        => new(
            RenderJobId: Guid.NewGuid(),
            JobId: jobId,
            BatchId: batchId,
            Language: language,
            SceneNumber: scene,
            Mode: RenderMode.Cinematic2D,
            SceneWorkspacePath: $"/tmp/{jobId}/scene-{scene:000}",
            OutputDirectory: $"/tmp/{jobId}/out",
            AttemptNumber: 1,
            EnqueuedAtUtc: DateTime.UtcNow);

    private static RenderJobOutcome OutcomeFor(RenderJob j, RenderJobStatus status, string? reason = null)
        => new(
            RenderJobId: j.RenderJobId,
            JobId: j.JobId,
            BatchId: j.BatchId,
            Key: j.Key,
            Status: status,
            OutputPath: status == RenderJobStatus.Done ? $"{j.OutputDirectory}/scene-{j.SceneNumber:000}.mp4" : null,
            ErrorReason: reason,
            AttemptNumber: 1,
            DurationMs: 1234,
            ResolvedAtUtc: DateTime.UtcNow);

    [Fact]
    public async Task ScenarioA_15Jobs_3Languages_5Scenes_GateFiresExactlyOnce_AllSuccessful()
    {
        // 3 languages × 5 scenes = 15 jobs, mirroring the operator runbook's Scenario A.
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var languages = new[] { "English", "Telugu", "Hindi" };

        var gate = new InProcessRenderReadinessGate();
        var batch = new RenderBatch(batchId, jobId, languages, TotalScenes: 5, TotalJobs: 15, DateTime.UtcNow);
        await gate.RegisterBatchAsync(batch);

        var jobs = languages.SelectMany(lang => Enumerable.Range(1, 5).Select(s => NewJob(jobId, batchId, lang, s))).ToList();
        Assert.Equal(15, jobs.Count);

        // Record 14 Done outcomes — gate must NOT fire yet.
        RenderReadyEvent? evt = null;
        for (var i = 0; i < 14; i++)
        {
            evt = await gate.RecordOutcomeAsync(OutcomeFor(jobs[i], RenderJobStatus.Done));
            Assert.Null(evt);
        }

        // 15th Done outcome — gate fires exactly once with SuccessfulJobs=15.
        evt = await gate.RecordOutcomeAsync(OutcomeFor(jobs[14], RenderJobStatus.Done));
        Assert.NotNull(evt);
        Assert.Equal(jobId, evt!.JobId);
        Assert.Equal(batchId, evt.BatchId);
        Assert.Equal(15, evt.TotalJobs);
        Assert.Equal(15, evt.SuccessfulJobs);
        Assert.Equal(0, evt.FailedJobs);
    }

    [Fact]
    public async Task DuplicateOutcome_OnFiredBatch_ReturnsNull_ExactlyOnceLatch()
    {
        // Sister of Scenario A — proves the Interlocked.Exchange Fired flag locks the event.
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var gate = new InProcessRenderReadinessGate();
        await gate.RegisterBatchAsync(new RenderBatch(batchId, jobId, new[] { "English" }, 1, 1, DateTime.UtcNow));

        var job = NewJob(jobId, batchId, "English", 1);
        var first = await gate.RecordOutcomeAsync(OutcomeFor(job, RenderJobStatus.Done));
        Assert.NotNull(first);

        // Re-record the same outcome (at-least-once redelivery scenario from a real bus)
        // → gate must return null because Fired flag is already set.
        var second = await gate.RecordOutcomeAsync(OutcomeFor(job, RenderJobStatus.Done));
        Assert.Null(second);
    }

    [Fact]
    public async Task ScenarioC_DeadLettered_GateShortCircuits_CallerPublishesFailedEvent()
    {
        // Mirrors the runbook's Scenario C: a DeadLettered outcome must NOT fire RenderReady;
        // the worker's PublishBatchTerminalAsync owns the RenderBatchFailedEvent decision.
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var gate = new InProcessRenderReadinessGate();
        await gate.RegisterBatchAsync(new RenderBatch(batchId, jobId, new[] { "Telugu" }, 5, 5, DateTime.UtcNow));

        // Record 4 Done outcomes.
        for (var s = 1; s <= 4; s++)
        {
            var job = NewJob(jobId, batchId, "Telugu", s);
            var evt = await gate.RecordOutcomeAsync(OutcomeFor(job, RenderJobStatus.Done));
            Assert.Null(evt);
        }

        // 5th outcome is DeadLettered — gate returns null (NOT a RenderReady).
        var deadLettered = OutcomeFor(NewJob(jobId, batchId, "Telugu", 5), RenderJobStatus.DeadLettered, reason: "engine threw 3x");
        var terminal = await gate.RecordOutcomeAsync(deadLettered);
        Assert.Null(terminal);
    }

    [Fact]
    public async Task MixedDoneAndFailed_NoDeadLetter_GateFiresWithFailedJobsGreaterThanZero()
    {
        // This is the trigger for the worker's `if (readyEvent.FailedJobs > 0)` branch
        // in PublishBatchTerminalAsync — locked by lint fact #2 in
        // RenderQueueProducerWiringLintTests. Without DLQ, the gate still fires (resolved),
        // and the worker decides to publish RenderBatchFailedEvent because FailedJobs > 0.
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var gate = new InProcessRenderReadinessGate();
        await gate.RegisterBatchAsync(new RenderBatch(batchId, jobId, new[] { "English" }, 5, 5, DateTime.UtcNow));

        for (var s = 1; s <= 4; s++)
            await gate.RecordOutcomeAsync(OutcomeFor(NewJob(jobId, batchId, "English", s), RenderJobStatus.Done));

        var evt = await gate.RecordOutcomeAsync(OutcomeFor(NewJob(jobId, batchId, "English", 5), RenderJobStatus.Failed, reason: "missing asset"));
        Assert.NotNull(evt);
        Assert.Equal(5, evt!.TotalJobs);
        Assert.Equal(4, evt.SuccessfulJobs);
        Assert.Equal(1, evt.FailedJobs);
        Assert.True(evt.FailedJobs > 0, "Worker's PublishBatchTerminalAsync uses this >0 check to choose RenderBatchFailedEvent over RenderReadyEvent.");
    }

    [Fact]
    public async Task Store_InsertJobAsync_IsIdempotentByKey()
    {
        // Locks the contract that POST /api/render/batches duplicate-enqueue-by-Key returns false.
        var store = new InMemoryRenderJobStore();
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();
        var job = NewJob(jobId, batchId, "English", 1);

        Assert.True(await store.InsertJobAsync(job));
        Assert.False(await store.InsertJobAsync(job)); // same Key — idempotent no-op
    }

    [Fact]
    public async Task Pool_EnqueueDequeue_IsFifo_AndQueueDepthTracksAccurately()
    {
        // Locks the runbook's Scenario A "queueDepth peaks at workerCount then drains to 0"
        // and Scenario D's interleaved-batches contract — both depend on FIFO + accurate depth.
        var pool = new InMemoryRenderWorkerPool(capacity: 16);
        var jobId = Guid.NewGuid();
        var batchId = Guid.NewGuid();

        var j1 = NewJob(jobId, batchId, "English", 1);
        var j2 = NewJob(jobId, batchId, "English", 2);
        var j3 = NewJob(jobId, batchId, "English", 3);

        await pool.EnqueueAsync(j1);
        await pool.EnqueueAsync(j2);
        await pool.EnqueueAsync(j3);
        Assert.Equal(3, pool.CurrentQueueDepth);

        var d1 = await pool.DequeueAsync();
        var d2 = await pool.DequeueAsync();
        var d3 = await pool.DequeueAsync();

        Assert.Equal(j1.RenderJobId, d1!.RenderJobId);
        Assert.Equal(j2.RenderJobId, d2!.RenderJobId);
        Assert.Equal(j3.RenderJobId, d3!.RenderJobId);
        Assert.Equal(0, pool.CurrentQueueDepth);
    }
}
