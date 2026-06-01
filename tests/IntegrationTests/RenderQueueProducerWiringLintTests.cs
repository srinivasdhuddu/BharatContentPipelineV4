// RQ.6 — Lint locks for the CinematicRenderService render-queue producer wiring.
// Pure file-grep (no compile-time dep on CinematicRenderService.csproj). Sister of
// RenderQueueConsumerWiringLintTests (RQ.7) which locks the orchestrator-side consumer.
using System;
using System.IO;
using FluentAssertions;
using Xunit;

namespace IntegrationTests;

public sealed class RenderQueueProducerWiringLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException("repo root not found");
        return dir.FullName;
    }

    private static string Read(string relative)
    {
        var full = Path.Combine(RepoRoot(), relative.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(full).Should().BeTrue($"required file '{relative}' must exist");
        return File.ReadAllText(full);
    }

    [Fact]
    public void CompositeRenderJobDispatcher_FileExists_AndRoutesByMode()
    {
        var src = Read("src/CinematicRenderService/Services/RenderQueue/CompositeRenderJobDispatcher.cs");
        src.Should().Contain("class CompositeRenderJobDispatcher");
        src.Should().Contain("IRenderJobDispatcher");
        src.Should().Contain("IRenderEngine");
        // Mode-routing dictionary is the load-bearing contract — locks against future "find
        // engine via reflection" rewrites that would silently lose RM.7's count-of-4 lint.
        src.Should().Contain("Dictionary<");
        src.Should().Contain("RenderJobStatus.Done");
        src.Should().Contain("RenderJobStatus.Failed");
        // OperationCanceledException must propagate (cooperative shutdown discipline).
        src.Should().Contain("OperationCanceledException");
    }

    [Fact]
    public void RenderQueueWorker_FileExists_AndPublishesThreeBusEvents()
    {
        var src = Read("src/CinematicRenderService/Services/RenderQueue/RenderQueueWorker.cs");
        src.Should().Contain("class RenderQueueWorker");
        src.Should().Contain("BackgroundService");
        // Wire constants — locks the routing keys against silent drift.
        src.Should().Contain("\"render\"");
        src.Should().Contain("\"render.job.progress\"");
        src.Should().Contain("\"render.batch.ready\"");
        src.Should().Contain("\"render.batch.failed\"");
        // All 3 events must be published.
        src.Should().Contain("RenderJobProgressEvent");
        src.Should().Contain("RenderReadyEvent");
        src.Should().Contain("RenderBatchFailedEvent");
        // Failed-batch routing decision: FailedJobs > 0 → batch.failed; else batch.ready.
        src.Should().Contain("FailedJobs > 0");
    }

    [Fact]
    public void RenderQueueController_FileExists_AndExposesEnqueueAndStatus()
    {
        var src = Read("src/CinematicRenderService/Controllers/RenderQueueController.cs");
        src.Should().Contain("class RenderQueueController");
        src.Should().Contain("[Route(\"api/render/batches\")]");
        src.Should().Contain("[HttpPost]");
        src.Should().Contain("[HttpGet(\"{batchId:guid}\")]");
        src.Should().Contain("RegisterBatchAsync");
        src.Should().Contain("EnqueueAsync");
        src.Should().Contain("GetOutcomesForBatchAsync");
    }

    [Fact]
    public void CinematicRenderService_Program_DeclaresRenderQueueProducerBlock()
    {
        var src = Read("src/CinematicRenderService/Program.cs");
        // RQ.6 marker — locks the block as findable by future readers.
        src.Should().Contain("RQ.6");
        // Triad registration (FQN aliases used to avoid collision with CRS-local IRenderJobStore).
        src.Should().Contain("IRenderWorkerPool, InMemoryRenderWorkerPool");
        src.Should().Contain("IRenderReadinessGate, InProcessRenderReadinessGate");
        src.Should().Contain("IRenderJobDispatcher, CompositeRenderJobDispatcher");
        src.Should().Contain("RqJobStore");
        // Worker is gated on hasBus (sister of BL.2 discipline).
        src.Should().Contain("AddHostedService<RenderQueueWorker>");
        src.Should().Contain("hasBus");
    }
}
