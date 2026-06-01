// RQ artefacts lint test — shape lock for the cold-start render queue (sister of
// AssetIntelligenceArtefactsLintTests). Verifies (a) every required file ships, (b) the
// readiness gate fires exactly once, (c) the worker pool tracks depth correctly,
// (d) MessageCatalog has the 3 RQ rows on the render exchange, (e) RenderMode is locked
// at 4 values + RenderJobStatus at 6.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Intelligence.Render;
using Xunit;

namespace IntegrationTests;

public class RenderQueueArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Contracts/Render/V1/RenderQueueContracts.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Render/IRenderQueue.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Render/InMemoryRenderWorkerPool.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Render/InMemoryRenderJobStore.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Render/InProcessRenderReadinessGate.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Render/HeuristicRenderJobDispatcher.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required RQ file missing: {relativePath}");
    }

    [Fact]
    public void RenderMode_HasFourLockedValues()
    {
        var values = Enum.GetValues<RenderMode>();
        Assert.Equal(4, values.Length);
        Assert.Contains(RenderMode.Cinematic2D, values);
        Assert.Contains(RenderMode.Slideshow, values);
        Assert.Contains(RenderMode.BlenderParametric, values);
        Assert.Contains(RenderMode.BlenderAutoDirected, values);
    }

    [Fact]
    public void RenderJobStatus_HasSixLockedValues()
    {
        var values = Enum.GetValues<RenderJobStatus>();
        Assert.Equal(6, values.Length);
    }

    [Fact]
    public async Task WorkerPool_TracksDepthCorrectly()
    {
        var pool = new InMemoryRenderWorkerPool(capacity: 8);
        Assert.Equal(0, pool.CurrentQueueDepth);

        var job = MakeJob();
        await pool.EnqueueAsync(job);
        Assert.Equal(1, pool.CurrentQueueDepth);

        var dequeued = await pool.DequeueAsync();
        Assert.NotNull(dequeued);
        Assert.Equal(job.Key, dequeued!.Key);
        Assert.Equal(0, pool.CurrentQueueDepth);
    }

    [Fact]
    public async Task ReadinessGate_FiresExactlyOnce()
    {
        var gate = new InProcessRenderReadinessGate();
        var batchId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var batch = new RenderBatch(batchId, jobId, ["en"], TotalScenes: 2, TotalJobs: 2, StartedAtUtc: DateTime.UtcNow);
        await gate.RegisterBatchAsync(batch);

        var first = await gate.RecordOutcomeAsync(MakeOutcome(jobId, batchId, "scene1", RenderJobStatus.Done));
        Assert.Null(first); // 1 of 2 → not ready yet

        var second = await gate.RecordOutcomeAsync(MakeOutcome(jobId, batchId, "scene2", RenderJobStatus.Done));
        Assert.NotNull(second);
        Assert.Equal(2, second!.SuccessfulJobs);
        Assert.Equal(0, second.FailedJobs);

        // Duplicate completion must NOT re-fire.
        var third = await gate.RecordOutcomeAsync(MakeOutcome(jobId, batchId, "scene2", RenderJobStatus.Done));
        Assert.Null(third);
    }

    [Fact]
    public async Task Dispatcher_ProducesDoneOutcomeWithMatchingKey()
    {
        var dispatcher = new HeuristicRenderJobDispatcher();
        var job = MakeJob();
        var outcome = await dispatcher.DispatchAsync(job);
        Assert.Equal(RenderJobStatus.Done, outcome.Status);
        Assert.Equal(job.Key, outcome.Key);
        Assert.NotNull(outcome.OutputPath);
        Assert.True(outcome.DurationMs > 0);
    }

    [Fact]
    public async Task JobStore_IsIdempotentByKey()
    {
        var store = new InMemoryRenderJobStore();
        var job = MakeJob();

        var firstInsert = await store.InsertJobAsync(job);
        var secondInsert = await store.InsertJobAsync(job);

        Assert.True(firstInsert);
        Assert.False(secondInsert); // duplicate Key swallowed
    }

    [Fact]
    public void MessageCatalog_HasRenderJobProgressEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(RenderJobProgressEvent));
        Assert.NotNull(entry);
        Assert.Equal("CinematicRenderService", entry!.Producer);
        Assert.Equal("render.job.progress", entry.RoutingKey);
        Assert.Contains("OrchestratorService", entry.Consumers);
    }

    [Fact]
    public void MessageCatalog_HasRenderReadyEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(RenderReadyEvent));
        Assert.NotNull(entry);
        Assert.Equal("render.batch.ready", entry!.RoutingKey);
    }

    [Fact]
    public void MessageCatalog_HasRenderBatchFailedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(RenderBatchFailedEvent));
        Assert.NotNull(entry);
        Assert.Equal("render.batch.failed", entry!.RoutingKey);
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private static RenderJob MakeJob() => new(
        RenderJobId: Guid.NewGuid(),
        JobId: Guid.NewGuid(),
        BatchId: Guid.NewGuid(),
        Language: "en",
        SceneNumber: 1,
        Mode: RenderMode.Cinematic2D,
        SceneWorkspacePath: "/tmp/job/workspace",
        OutputDirectory: "/tmp/job/out",
        AttemptNumber: 1,
        EnqueuedAtUtc: DateTime.UtcNow);

    private static RenderJobOutcome MakeOutcome(Guid jobId, Guid batchId, string key, RenderJobStatus status) => new(
        RenderJobId: Guid.NewGuid(),
        JobId: jobId,
        BatchId: batchId,
        Key: key,
        Status: status,
        OutputPath: "/tmp/out.mp4",
        ErrorReason: null,
        AttemptNumber: 1,
        DurationMs: 1000,
        ResolvedAtUtc: DateTime.UtcNow);
}
