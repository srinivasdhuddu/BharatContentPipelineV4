using Xunit;

namespace IntegrationTests;

/// <summary>
/// INTEL.9 — guards the existence + shape of every Adaptive Cinematic OS
/// artefact authored across INTEL.0–8.  Lightweight presence + content checks;
/// concrete behaviour is exercised by the Harness scenario S07_Adaptive.
/// </summary>
public sealed class IntelArtefactsLintTests
{
    public static IEnumerable<object[]> RequiredArtefacts => new[]
    {
        // INTEL.0
        new object[] { "docs/ADR-0011-adaptive-cinematic-os.md" },
        // INTEL.1 — identity
        new object[] { "docs/identity-system.md" },
        new object[] { "src/SharedLibrary/Intelligence/Identity/CharacterIdentity.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Identity/IdentityValidationResult.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Identity/IIdentityValidator.cs" },
        // INTEL.2 — planning
        new object[] { "docs/scene-render-planning.md" },
        new object[] { "src/SharedLibrary/Intelligence/Planning/SceneRenderPlan.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Planning/ISceneRenderModePlanner.cs" },
        // INTEL.3 — decisions
        new object[] { "docs/ml-decision-models.md" },
        new object[] { "src/SharedLibrary/Intelligence/Decisions/DecisionTrainingExample.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Decisions/IDecisionHeads.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Decisions/HeuristicDecisionHeads.cs" },
        // INTEL.4 — feedback
        new object[] { "docs/lab-feedback-loop.md" },
        new object[] { "src/SharedLibrary/Intelligence/Feedback/LabFeedbackEvent.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Feedback/IVideoLabFeedbackEngine.cs" },
        // INTEL.5 — priority
        new object[] { "docs/asset-priority-graph.md" },
        new object[] { "src/SharedLibrary/Intelligence/Priority/AssetPriorityGraph.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Priority/IAssetPriorityResolver.cs" },
        // INTEL.6 — DB
        new object[] { "src/SharedLibrary/Intelligence/Data/IntelDbContext.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Data/IntelEntities.cs" },
        // INTEL.7 — seed (story-agnostic facade post-U.3)
        new object[] { "src/SharedLibrary/Intelligence/Seed/IntelSeedData.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Seed/IIntelSeedFactory.cs" },
        new object[] { "src/SharedLibrary/Intelligence/Seed/Stories/T7KrishnaArjunaSeed.cs" },
        // INTEL.8 — harness scenario
        new object[] { "tests/Harness/Scenarios/S07_Adaptive.cs" },
        // INTEL.9 — smoke
        new object[] { "infra/intel/SMOKE.md" },
    };

    [Theory]
    [MemberData(nameof(RequiredArtefacts))]
    public void Required_Intel_Artefact_Exists(string relativePath)
    {
        var full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"INTEL artefact missing: {relativePath}");
    }

    [Fact]
    public void Identity_Threshold_Constants_Are_Locked()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Identity", "IdentityValidationResult.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("AcceptCosine = 0.95f", src);
        Assert.Contains("RegenerateFloor = 0.85f", src);
    }

    [Fact]
    public void IntelDbContext_Has_All_Eight_DbSets()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Data", "IntelDbContext.cs");
        var src = File.ReadAllText(path);
        var required = new[]
        {
            "CharacterIdentities",
            "IdentityValidationResults",
            "SceneRenderPlans",
            "DecisionTrainingExamples",
            "DecisionPredictions",
            "LabFeedbackEvents",
            "AssetPriorityNodes",
            "AssetReadinessEntries",
        };
        foreach (var dbset in required)
            Assert.True(src.Contains($"DbSet<{dbset[..^1]}", StringComparison.Ordinal)
                     || src.Contains(dbset, StringComparison.Ordinal),
                $"IntelDbContext is missing DbSet '{dbset}'");
        Assert.Contains("HasDefaultSchema(SchemaName)", src);
        Assert.Contains("\"intel\"", src);
    }

    [Fact]
    public void Seed_Has_Two_Identities_And_Eight_Asset_Nodes()
    {
        // N18 Phase U Wave U.3: pilot anchors migrated from the
        // story-agnostic facade `IntelSeedData.cs` to the dedicated
        // pilot-story factory under Stories/. Assert against the
        // pilot file now; the facade is verified separately by
        // `Facade_Is_Story_Agnostic`.
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Seed", "Stories", "T7KrishnaArjunaSeed.cs");
        var src = File.ReadAllText(path);
        Assert.Contains("CharacterName = \"Krishna\"", src);
        Assert.Contains("CharacterName = \"Arjuna\"", src);
        Assert.Contains("char/krishna", src);
        Assert.Contains("char/arjuna", src);
        Assert.Contains("prop/chariot", src);
        Assert.Contains("bg/kurukshetra-field", src);
        Assert.Contains("atmos/dust-particles", src);
    }

    [Fact]
    public void Facade_Is_Story_Agnostic()
    {
        // Charter rule 12 (truthful verdict) for U.3: assert the
        // facade carries NO pilot DATA literals (asset keys,
        // costume profiles, identity GUIDs). The type-name
        // reference `T7KrishnaArjunaSeedFactory` is permitted as
        // the bootstrap default — composition roots may swap it
        // out via `IntelSeedData.Default`. Any future regression
        // that re-bakes a story-shaped data literal into the
        // kernel facade fails this gate.
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Seed", "IntelSeedData.cs");
        var src = File.ReadAllText(path);
        Assert.DoesNotContain("CharacterName", src);
        Assert.DoesNotContain("char/krishna", src);
        Assert.DoesNotContain("char/arjuna", src);
        Assert.DoesNotContain("prop/chariot", src);
        Assert.DoesNotContain("prop/gandiva-bow", src);
        Assert.DoesNotContain("bg/kurukshetra-field", src);
        Assert.Contains("IIntelSeedFactory", src);
        Assert.Contains("Default", src);
    }

    [Fact]
    public void LabFeedbackKind_Has_Ten_Locked_Values()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Feedback", "LabFeedbackEvent.cs");
        var src = File.ReadAllText(path);
        var required = new[]
        {
            "SlowScene", "SpeedScene", "ChangeEmotion", "ReplaceVoice", "ReplaceAsset",
            "EditCaption", "AdjustMotion", "PinRenderMode", "AddTransition", "ApproveScene",
        };
        foreach (var v in required)
            Assert.True(src.Contains(v, StringComparison.Ordinal),
                $"LabFeedbackKind missing locked value '{v}'");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
