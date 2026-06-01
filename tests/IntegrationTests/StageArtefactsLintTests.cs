using Xunit;

namespace IntegrationTests;

/// <summary>
/// STAGE.6 — guards the existence + shape of every Cinematic Conductor
/// artefact authored across STAGE.0–5.  Mirrors <see cref="IntelArtefactsLintTests"/>;
/// behaviour is exercised by the Harness scenario S08_Conductor.
/// </summary>
public sealed class StageArtefactsLintTests
{
    public static IEnumerable<object[]> RequiredArtefacts => new[]
    {
        // STAGE.0 — ADR
        new object[] { "docs/adr/0012-cinematic-conductor.md" },
        // STAGE.1 — execution plan superset (gap A)
        new object[] { "src/SharedLibrary/Intelligence/Execution/SceneExecutionPlan.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Execution/ExperiencePlan.cs" },
        // STAGE.2 — conductor (gap B)
        new object[] { "src/SharedLibrary/Intelligence/Execution/ICinematicConductor.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Execution/HeuristicCinematicConductor.cs" },
        // STAGE.3 — ETA engine (gap C)
        new object[] { "src/SharedLibrary/Intelligence/Execution/EtaEngine.cs" },
        // STAGE.4 — IRenderEngine + fallback chain (gap D / RM.0 pulled forward)
        new object[] { "src/SharedLibrary/RenderEngines/IRenderEngine.cs" },
        new object[] { "src/SharedLibrary/RenderEngines/FallbackRenderEngine.cs" },
        // STAGE.5 — harness scenario
        new object[] { "tests/Harness/Scenarios/S08_Conductor.cs" },
    };

    [Theory]
    [MemberData(nameof(RequiredArtefacts))]
    public void Required_Stage_Artefact_Exists(string relativePath)
    {
        var full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"STAGE artefact missing: {relativePath}");
    }

    [Fact]
    public void ExperiencePlan_References_All_Five_Intel_Contracts()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Execution", "ExperiencePlan.cs");
        var src = File.ReadAllText(path);
        // Must surface all five INTEL contract output types.
        Assert.Contains("SceneRenderPlan ", src);                  // INTEL.2
        Assert.Contains("AssetReadinessSchedule ", src);           // INTEL.5
        Assert.Contains("IdentityValidationResult", src);          // INTEL.1
        Assert.Contains("DecisionPrediction", src);                // INTEL.3
        // INTEL.4 (feedback) is consumed by the Conductor, summarised in rationale.
        Assert.Contains("ConductorRationale", src);
    }

    [Fact]
    public void Conductor_Wires_All_Intel_Collaborators()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Execution", "HeuristicCinematicConductor.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("ISceneRenderModePlanner", src);
        Assert.Contains("IAssetPriorityResolver", src);
        Assert.Contains("IIdentityValidator", src);
        Assert.Contains("IRenderModeClassifier", src);
        Assert.Contains("IAssetReusePredictor", src);
        Assert.Contains("ISceneComplexityScorer", src);
        Assert.Contains("IRetentionPredictor", src);
        Assert.Contains("IVideoLabFeedbackEngine", src);
    }

    [Fact]
    public void EtaEngine_Has_Confirmation_Gate()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Execution", "EtaEngine.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("ConfirmationToken", src);
        Assert.Contains("ConfirmDurationThreshold", src);
        Assert.Contains("ConfirmCostThresholdUsd", src);
    }

    [Fact]
    public void IRenderEngine_Declares_Four_Required_Members()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "RenderEngines", "IRenderEngine.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("interface IRenderEngine", src);
        Assert.Contains("EngineId", src);
        Assert.Contains("Mode", src);
        Assert.Contains("EstimateAsync", src);
        Assert.Contains("RenderAsync", src);
        Assert.Contains("RenderPlan", src);
        Assert.Contains("RenderResult", src);
        Assert.Contains("RenderEstimate", src);
        Assert.Contains("RenderEngineCapabilities", src);
    }

    [Fact]
    public void FallbackRenderEngine_Emits_PinRenderMode_Feedback()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "RenderEngines", "FallbackRenderEngine.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("LabFeedbackKind.PinRenderMode", src);
        Assert.Contains("IVideoLabFeedbackEngine", src);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
