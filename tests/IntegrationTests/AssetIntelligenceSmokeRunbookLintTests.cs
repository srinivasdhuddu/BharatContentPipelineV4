// AI.10 — Lint locks for the live-smoke runbook + closed-loop contract test.
// Sister of RenderQueueSmokeRunbookLintTests (RQ.9). File-grep style, no compile-time dep.

using System;
using System.IO;
using Xunit;

namespace IntegrationTests;

public sealed class AssetIntelligenceSmokeRunbookLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void AI10_Runbook_FileExists_AndCoversAllThreeScenarios()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "AI_SMOKE_RUNBOOK.md");
        Assert.True(File.Exists(path), $"AI.10 runbook missing at {path}");

        var text = File.ReadAllText(path);
        Assert.Contains("Scenario A", text);
        Assert.Contains("Scenario B", text);
        Assert.Contains("Scenario C", text);
        Assert.Contains("Pass criteria", text);
        // Scenario-specific anchors so a future refactor that swaps scenarios silently is caught.
        Assert.Contains("Bhagavad Gita", text);
        Assert.Contains("krishna", text);
        Assert.Contains("ETA", text);
    }

    [Fact]
    public void AI10_Runbook_ReferencesCanonicalEventNamesAndRoutingKeys()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "AI_SMOKE_RUNBOOK.md");
        var text = File.ReadAllText(path);

        // Locks wire-format references — a routing-key rename without runbook update fails here.
        Assert.Contains("asset.manifest.ready", text);
        Assert.Contains("asset.item.generated", text);
        Assert.Contains("AssetReadyEvent", text);
        // The 5 ai.* tables in the schema must be referenced for operator queries.
        Assert.Contains("ai.AssetRegistry", text);
    }

    [Fact]
    public void AI10_ClosedLoopSmokeTest_FileExists_AndExercisesContractTriad()
    {
        var path = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "AssetIntelligenceClosedLoopSmokeTests.cs");
        Assert.True(File.Exists(path), $"AI.10 closed-loop test missing at {path}");

        var text = File.ReadAllText(path);
        // Contract triad exercised directly.
        Assert.Contains("InProcessReadinessGate", text);
        Assert.Contains("HeuristicAssetPlanner", text);
        Assert.Contains("AssetResolutionVerdict.ExactKeyHit", text);
        Assert.Contains("AssetResolutionVerdict.Miss", text);

        // All 6 fact names locked in.
        Assert.Contains("ScenarioA_TwelveItemManifest_AllGenerated_GateFiresExactlyOnce", text);
        Assert.Contains("PendingMiss_AtFullCount_GateStaysNull", text);
        Assert.Contains("ScenarioB_MixedReuseAndGenerated", text);
        Assert.Contains("DuplicateResolution_OnFiredManifest_ReturnsNull_ExactlyOnceLatch", text);
        Assert.Contains("HeuristicAssetPlanner_RoundTrip", text);
        Assert.Contains("AssetItem_Key_IsStableAcrossInstances", text);
    }
}
