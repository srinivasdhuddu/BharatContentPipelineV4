// BL.9 — Lint that locks the BL_SMOKE_RUNBOOK.md structure + canonical wire
// references + the closed-loop test surface.  Sister of
// RenderQueueSmokeRunbookLintTests + AssetIntelligenceSmokeRunbookLintTests.

using FluentAssertions;

namespace IntegrationTests;

public sealed class BlenderSmokeRunbookLintTests
{
    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx")))
            dir = Path.GetDirectoryName(dir);
        dir.Should().NotBeNull("repo root must contain BharatContentPipelineV3.slnx");
        return dir!;
    }

    [Fact]
    public void BL9_Runbook_FileExists_AndCoversAllThreeScenarios()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "BL_SMOKE_RUNBOOK.md");
        File.Exists(path).Should().BeTrue($"BL.9 runbook missing: {path}");

        var text = File.ReadAllText(path);

        // Three scenarios + Pass criteria + What's-NOT-covered section.
        text.Should().Contain("Scenario A");
        text.Should().Contain("Scenario B");
        text.Should().Contain("Scenario C");
        text.Should().Contain("Pass criteria");
        text.Should().Contain("does NOT cover");

        // Scenario-specific anchors — locked so a refactor that swaps stories without
        // updating these anchors fails loudly.
        text.Should().Contain("Panchatantra");
        text.Should().Contain("complexity-gate");
        text.Should().Contain("Parallax2_5D");
        text.Should().Contain("speedup");
    }

    [Fact]
    public void BL9_Runbook_ReferencesCanonicalEventNamesAndExchangesAndQueues()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "BL_SMOKE_RUNBOOK.md");
        var text = File.ReadAllText(path);

        // Routing keys / exchanges / queue names — wire format references.  A rename
        // upstream without runbook update fails here.
        text.Should().Contain("blender.render.scene.requested");
        text.Should().Contain("blender.render.character.requested");
        text.Should().Contain("blender.job.completed");
        text.Should().Contain("blender.job.failed");
        text.Should().Contain("blender-worker.scene");
        text.Should().Contain("blender-worker.character");

        // Closeable-on-this-build pointer — directs the operator to the in-process surface.
        text.Should().Contain("BlenderJobClosedLoopSmokeTests");
    }

    [Fact]
    public void BL9_ClosedLoopSmokeTest_FileExists_AndExercisesContractTriad()
    {
        var path = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "BlenderJobClosedLoopSmokeTests.cs");
        File.Exists(path).Should().BeTrue();
        var text = File.ReadAllText(path);

        // Triad of types whose contract is being locked.
        text.Should().Contain("BlenderJobCompletionRegistry");
        text.Should().Contain("RabbitMqBlenderJobService");
        text.Should().Contain("BlenderJobCompletedHandler");
        text.Should().Contain("BlenderJobFailedHandler");
        text.Should().Contain("BlenderJobFailedException");
        text.Should().Contain("AssumeHealthyBlenderQueueProbe");

        // All 8 facts must be present — accidental erosion fails here.
        text.Should().Contain("Registry_HappyPath_RegisterThenComplete_ResolvesAwaiter");
        text.Should().Contain("Registry_CompoundKey_SameJobId_DifferentScenes_ResolveIndependently");
        text.Should().Contain("Registry_DuplicateRegister_OnSameKey_Throws");
        text.Should().Contain("Registry_OrphanedCompletion_ReturnsFalse_DoesNotThrow_LocksRestartSafetyInvariant");
        text.Should().Contain("SubmitAsync_HappyPath_PublishesCommand_ThenCompletedHandler_ResolvesTcs");
        text.Should().Contain("SubmitAsync_FailedEvent_PropagatesBlenderJobFailedException_WithStructuredFailure");
        text.Should().Contain("SubmitAsync_BusPublishFailure_PopsTcs_DoesNotLeak");
        text.Should().Contain("AssumeHealthyBlenderQueueProbe_ColdStart_AlwaysReturns_1_0");
    }
}
