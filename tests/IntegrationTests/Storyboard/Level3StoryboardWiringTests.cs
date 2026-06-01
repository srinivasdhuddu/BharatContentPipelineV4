using System;
using System.IO;
using Xunit;

namespace IntegrationTests.Storyboard;

/// <summary>
/// LEVEL3 Phase 18 — Storyboard wiring guard.
///
/// The Playwright hero spec is the gate; this xUnit class guards the
/// fact that the spec, the demo seed, and the level3-fusion folder remain
/// wired into the repository so CI cannot silently drift.
/// </summary>
public class Level3StoryboardWiringTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx"))) return dir.FullName;
        }
        throw new InvalidOperationException("repo root not found from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Storyboard_Spec_Exists_In_Level3_Fusion_Folder()
    {
        var p = Path.Combine(RepoRoot(), "tests", "ux-audit", "level3-fusion", "73-level3-storyboard.spec.ts");
        Assert.True(File.Exists(p), "missing 73-level3-storyboard.spec.ts at " + p);
    }

    [Fact]
    public void Storyboard_Spec_Is_Gated_On_Run_Innovation_Lock()
    {
        var p = Path.Combine(RepoRoot(), "tests", "ux-audit", "level3-fusion", "73-level3-storyboard.spec.ts");
        var src = File.ReadAllText(p);
        Assert.Contains("RUN_INNOVATION_LOCK", src);
        Assert.Contains("test.skip(!RUN", src);
    }

    [Fact]
    public void Storyboard_Spec_Hits_Cil_Flow_Run()
    {
        var p = Path.Combine(RepoRoot(), "tests", "ux-audit", "level3-fusion", "73-level3-storyboard.spec.ts");
        var src = File.ReadAllText(p);
        Assert.Contains("/api/cil/flow/run", src);
        Assert.Contains("cognitiveBundleHash", src);
        Assert.Contains("structuralBindingOk", src);
    }

    [Fact]
    public void Demo_Story_Markdown_Seed_Is_Committed()
    {
        var p = Path.Combine(RepoRoot(), "demo", "LEVEL3_STORY.md");
        Assert.True(File.Exists(p), "missing demo/LEVEL3_STORY.md");
        var src = File.ReadAllText(p);
        Assert.Contains("Level-3 Fusion Lock", src);
        Assert.Contains("8-step fused saga", src.Replace("**", string.Empty), StringComparison.OrdinalIgnoreCase);
    }
}
