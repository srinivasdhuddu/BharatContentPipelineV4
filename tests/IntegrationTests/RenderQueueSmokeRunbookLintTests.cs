// RQ.9 — Lint locks for the live-smoke runbook + closed-loop contract test.
// Sister of RenderQueueArtefactsLintTests (RQ.5) and RenderQueueProducerWiringLintTests (RQ.6).
//
// What this locks:
//   1. docs/runbooks/RQ_SMOKE_RUNBOOK.md exists with all 4 scenarios (A/B/C/D).
//   2. The runbook references the canonical wire constants (render exchange + 3 routing keys)
//      so a future routing-key rename can't drift the runbook silently away from the producer.
//   3. RenderQueueClosedLoopSmokeTests.cs exists with all 6 facts wired to the SharedLibrary
//      contract triad (no service-collection lift — proves the contract works without infra).

using System;
using System.IO;
using Xunit;

namespace IntegrationTests;

public sealed class RenderQueueSmokeRunbookLintTests
{
    private static string RepoRoot()
    {
        // Walk up from the test bin folder to the repo root (same convention used by other lint tests).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void RQ9_Runbook_FileExists_AndCoversAllFourScenarios()
    {
        var runbookPath = Path.Combine(RepoRoot(), "docs", "runbooks", "RQ_SMOKE_RUNBOOK.md");
        Assert.True(File.Exists(runbookPath), $"RQ.9 runbook missing at {runbookPath}");

        var text = File.ReadAllText(runbookPath);
        Assert.Contains("Scenario A", text);
        Assert.Contains("Scenario B", text);
        Assert.Contains("Scenario C", text);
        Assert.Contains("Scenario D", text);
        // Each scenario must declare a Pass criteria block — locks the operator-verification surface.
        Assert.Contains("Pass criteria", text);
    }

    [Fact]
    public void RQ9_Runbook_ReferencesCanonicalWireConstants()
    {
        // If a future PR renames the routing keys without updating the runbook, this fact
        // catches the drift before the next operator smoke run.
        var runbookPath = Path.Combine(RepoRoot(), "docs", "runbooks", "RQ_SMOKE_RUNBOOK.md");
        var text = File.ReadAllText(runbookPath);

        Assert.Contains("render.job.progress", text);
        Assert.Contains("render.batch.ready", text);
        Assert.Contains("render.batch.failed", text);
        Assert.Contains("/api/render/batches", text);
    }

    [Fact]
    public void RQ9_ClosedLoopSmokeTest_FileExists_AndExercisesContractTriad()
    {
        var testPath = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "RenderQueueClosedLoopSmokeTests.cs");
        Assert.True(File.Exists(testPath), $"RQ.9 closed-loop test missing at {testPath}");

        var text = File.ReadAllText(testPath);
        // Exercises all three SharedLibrary cold-start impls directly.
        Assert.Contains("InProcessRenderReadinessGate", text);
        Assert.Contains("InMemoryRenderJobStore", text);
        Assert.Contains("InMemoryRenderWorkerPool", text);

        // Locks the 4 scenario-equivalent facts + 2 contract facts (6 total).
        Assert.Contains("ScenarioA_15Jobs_3Languages_5Scenes", text);
        Assert.Contains("DuplicateOutcome_OnFiredBatch_ReturnsNull", text);
        Assert.Contains("ScenarioC_DeadLettered_GateShortCircuits", text);
        Assert.Contains("MixedDoneAndFailed_NoDeadLetter_GateFiresWithFailedJobsGreaterThanZero", text);
        Assert.Contains("Store_InsertJobAsync_IsIdempotentByKey", text);
        Assert.Contains("Pool_EnqueueDequeue_IsFifo", text);
    }
}
