// VL.cog.mode — Functional facts for JobRenderModeProfiler.
//
// Locks the job-level rollup that bridges Stage 2 (per-scene render-mode
// planning) into Stage 3 (asset planning) and Stage 8 (cost surfaces).

using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class JobRenderModeProfilerTests
{
    private static SceneRenderModeDecision Decide(int scene, RenderMode mode, float confidence = 0.80f) =>
        new(scene, mode, confidence, new[] { "test" });

    private static SceneRenderPlan Plan(params SceneRenderModeDecision[] decisions) =>
        new(System.Guid.NewGuid(), decisions, System.DateTimeOffset.UtcNow);

    // ─── Empty plan: defensive default ───────────────────────────────────

    [Fact]
    public void Build_EmptyPlan_ReturnsZerosAndSafeDefaultMode()
    {
        var profile = JobRenderModeProfiler.Build(Plan());

        profile.TotalSceneCount.Should().Be(0);
        profile.DominantMode.Should().Be(RenderMode.Slideshow);
        profile.WeightedFullRenderMs.Should().Be(0);
        profile.BlenderSceneCount.Should().Be(0);
        profile.IsBlenderHeavy.Should().BeFalse();
        profile.IsSlideshowHeavy.Should().BeFalse();
        profile.OverallConfidence.Should().Be(0);
    }

    // ─── Dominant mode + tie-break ───────────────────────────────────────

    [Fact]
    public void Build_DominantMode_IsHighestCountMode()
    {
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.Parallax2_5D),
            Decide(4, RenderMode.Slideshow),
            Decide(5, RenderMode.BlenderParametric)));

        profile.DominantMode.Should().Be(RenderMode.Parallax2_5D);
    }

    [Fact]
    public void Build_DominantTie_BreaksByLowerEnumValue_Deterministic()
    {
        // Slideshow=0, Parallax2_5D=1 → tie should resolve to Slideshow.
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Parallax2_5D),
            Decide(2, RenderMode.Slideshow)));

        profile.DominantMode.Should().Be(RenderMode.Slideshow);
    }

    [Fact]
    public void Build_RepeatedCalls_ProduceIdenticalProfile_Determinism()
    {
        var plan = Plan(
            Decide(1, RenderMode.BlenderParametric, 0.82f),
            Decide(2, RenderMode.Parallax2_5D, 0.71f),
            Decide(3, RenderMode.Slideshow, 0.85f));

        var a = JobRenderModeProfiler.Build(plan);
        var b = JobRenderModeProfiler.Build(plan);

        a.DominantMode.Should().Be(b.DominantMode);
        a.WeightedFullRenderMs.Should().Be(b.WeightedFullRenderMs);
        a.OverallConfidence.Should().Be(b.OverallConfidence);
    }

    // ─── Mix percentages ─────────────────────────────────────────────────

    [Fact]
    public void Build_ModeMix_SumsToOne_WhenScenesPresent()
    {
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Slideshow),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.Parallax2_5D),
            Decide(4, RenderMode.BlenderParametric)));

        profile.ModeMix.Values.Sum().Should().BeApproximately(1.0, 1e-9);
        profile.ModeMix[RenderMode.Parallax2_5D].Should().BeApproximately(0.5, 1e-9);
        profile.ModeMix[RenderMode.Slideshow].Should().BeApproximately(0.25, 1e-9);
        profile.ModeMix[RenderMode.BlenderParametric].Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void Build_ModeSceneCounts_MatchInputCounts()
    {
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Slideshow),
            Decide(2, RenderMode.Slideshow),
            Decide(3, RenderMode.BlenderAutoDirected)));

        profile.ModeSceneCounts[RenderMode.Slideshow].Should().Be(2);
        profile.ModeSceneCounts[RenderMode.BlenderAutoDirected].Should().Be(1);
        profile.TotalSceneCount.Should().Be(3);
    }

    // ─── Weighted full-render budget ─────────────────────────────────────

    [Fact]
    public void Build_WeightedFullRenderMs_IsSumNotAverage()
    {
        // 2 slideshow (25k ea) + 1 BlenderParametric (180k) = 230 000 ms.
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Slideshow),
            Decide(2, RenderMode.Slideshow),
            Decide(3, RenderMode.BlenderParametric)));

        profile.WeightedFullRenderMs.Should().Be((2 * 25_000) + 180_000);
    }

    [Fact]
    public void Build_WeightedFullRenderMs_FeedsEtaCalculator_AsFullRenderBudget()
    {
        // Composition test: profile.WeightedFullRenderMs is the value an
        // operator is meant to plug into JobEtaInput.MsForFullRender so the
        // ETA reflects the actual mode mix.
        var plan = Plan(
            Decide(1, RenderMode.BlenderParametric),  // 180k
            Decide(2, RenderMode.Parallax2_5D));     //  60k
        var profile = JobRenderModeProfiler.Build(plan);

        // Build a minimal renderable readiness with one Reuse slot.
        var verdict = new AssetReuseVerdict(
            new AssetRequirement("s1", "background"),
            AssetReuseDecision.Reuse,
            new AssetCandidate("a", 0.95, 0.90, false),
            0.925, "reuse");
        var readiness = AssetReuseEngine.Rollup(new[] { verdict });

        var eta = EtaCalculator.Estimate(new JobEtaInput(
            readiness, MsForFullRender: profile.WeightedFullRenderMs));

        eta.IsRenderable.Should().BeTrue();
        eta.RenderCostMs.Should().Be(240_000); // 180k + 60k flowed through
    }

    // ─── Blender / Slideshow heaviness flags ────────────────────────────

    [Fact]
    public void Build_IsBlenderHeavy_TrueWhenBlenderShareAtOrAbove30Percent()
    {
        // 2 of 5 scenes Blender = 40% → blender-heavy.
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.BlenderAutoDirected),
            Decide(3, RenderMode.Slideshow),
            Decide(4, RenderMode.Slideshow),
            Decide(5, RenderMode.Slideshow)));

        profile.IsBlenderHeavy.Should().BeTrue();
        profile.BlenderSceneCount.Should().Be(2);
    }

    [Fact]
    public void Build_IsBlenderHeavy_FalseWhenBelowThreshold()
    {
        // 1 of 5 = 20% → not heavy.
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.BlenderParametric),
            Decide(2, RenderMode.Parallax2_5D),
            Decide(3, RenderMode.Parallax2_5D),
            Decide(4, RenderMode.Slideshow),
            Decide(5, RenderMode.Slideshow)));

        profile.IsBlenderHeavy.Should().BeFalse();
        profile.BlenderSceneCount.Should().Be(1);
    }

    [Fact]
    public void Build_IsSlideshowHeavy_TrueWhenSlideshowShareAtOrAbove70Percent()
    {
        // 7 of 10 = exactly 70% → triggers batch-routing hint.
        var decisions = new[]
        {
            Decide(1, RenderMode.Slideshow), Decide(2, RenderMode.Slideshow),
            Decide(3, RenderMode.Slideshow), Decide(4, RenderMode.Slideshow),
            Decide(5, RenderMode.Slideshow), Decide(6, RenderMode.Slideshow),
            Decide(7, RenderMode.Slideshow),
            Decide(8, RenderMode.Parallax2_5D),
            Decide(9, RenderMode.Parallax2_5D),
            Decide(10, RenderMode.BlenderParametric),
        };
        var profile = JobRenderModeProfiler.Build(Plan(decisions));

        profile.IsSlideshowHeavy.Should().BeTrue();
    }

    // ─── Confidence rollups ──────────────────────────────────────────────

    [Fact]
    public void Build_OverallConfidence_IsMeanAcrossAllScenes()
    {
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Slideshow, 0.90f),
            Decide(2, RenderMode.Slideshow, 0.80f),
            Decide(3, RenderMode.Parallax2_5D, 0.70f)));

        profile.OverallConfidence.Should().BeApproximately((0.90 + 0.80 + 0.70) / 3, 1e-6);
    }

    [Fact]
    public void Build_MinSceneConfidence_IsWeakestLink()
    {
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Slideshow, 0.95f),
            Decide(2, RenderMode.Parallax2_5D, 0.42f),  // weakest
            Decide(3, RenderMode.BlenderParametric, 0.85f)));

        profile.MinSceneConfidence.Should().BeApproximately(0.42, 1e-6);
    }

    [Fact]
    public void Build_DominantConfidence_IsMeanOfDominantSliceOnly()
    {
        // Cinematic dominates (3 of 5); its scenes have confidences 0.6, 0.7, 0.8 → mean 0.70.
        // Slideshow scenes 0.99/0.99 must NOT skew the dominant confidence.
        var profile = JobRenderModeProfiler.Build(Plan(
            Decide(1, RenderMode.Parallax2_5D, 0.60f),
            Decide(2, RenderMode.Parallax2_5D, 0.70f),
            Decide(3, RenderMode.Parallax2_5D, 0.80f),
            Decide(4, RenderMode.Slideshow, 0.99f),
            Decide(5, RenderMode.Slideshow, 0.99f)));

        profile.DominantMode.Should().Be(RenderMode.Parallax2_5D);
        profile.DominantConfidence.Should().BeApproximately(0.70, 1e-6);
    }

    // ─── RenderModeBudgets table ─────────────────────────────────────────

    [Fact]
    public void RenderModeBudgets_FullRenderMs_BlenderCostsMoreThanSlideshow()
    {
        // Pin the per-mode budget table (architecture review §"render cost varies by mode").
        RenderModeBudgets.FullRenderMsPerScene(RenderMode.Slideshow)
            .Should().BeLessThan(RenderModeBudgets.FullRenderMsPerScene(RenderMode.Parallax2_5D));
        RenderModeBudgets.FullRenderMsPerScene(RenderMode.Parallax2_5D)
            .Should().BeLessThan(RenderModeBudgets.FullRenderMsPerScene(RenderMode.BlenderParametric));
        RenderModeBudgets.FullRenderMsPerScene(RenderMode.BlenderParametric)
            .Should().BeLessThan(RenderModeBudgets.FullRenderMsPerScene(RenderMode.BlenderAutoDirected));
    }

    [Fact]
    public void RenderModeBudgets_SuggestedThresholds_BlenderTighterThanSlideshow()
    {
        // Locks the policy: hero shots demand higher asset quality.
        RenderModeBudgets.SuggestedMinSimilarity(RenderMode.Slideshow)
            .Should().BeLessThan(RenderModeBudgets.SuggestedMinSimilarity(RenderMode.BlenderParametric));
        RenderModeBudgets.SuggestedMinSuitability(RenderMode.Slideshow)
            .Should().BeLessThan(RenderModeBudgets.SuggestedMinSuitability(RenderMode.BlenderAutoDirected));
    }

    [Fact]
    public void RenderModeBudgets_IsBlenderMode_OnlyBlenderModesReturnTrue()
    {
        RenderModeBudgets.IsBlenderMode(RenderMode.BlenderParametric).Should().BeTrue();
        RenderModeBudgets.IsBlenderMode(RenderMode.BlenderAutoDirected).Should().BeTrue();
        RenderModeBudgets.IsBlenderMode(RenderMode.Slideshow).Should().BeFalse();
        RenderModeBudgets.IsBlenderMode(RenderMode.Parallax2_5D).Should().BeFalse();
        RenderModeBudgets.IsBlenderMode(RenderMode.WorldSim).Should().BeFalse();
        RenderModeBudgets.IsBlenderMode(RenderMode.CharacterAnimated).Should().BeFalse();
    }

    // ─── End-to-end composition ──────────────────────────────────────────

    [Fact]
    public void Composition_PlanToProfileToEtaToBlenderJobCount_FullChain()
    {
        // Locks the full bridge: SceneRenderPlan → JobRenderModeProfile →
        // JobEtaInput (BlenderJobCount + MsForFullRender).
        var planner = new HeuristicSceneRenderModePlanner();
        var scenes = new[]
        {
            new SceneIntel(1, Complexity: 0.20f, EmotionIntensity: 0.30f, AssetAvailability: 0.90f, CostCeilingUsd: 0.30m), // → Slideshow
            new SceneIntel(2, Complexity: 0.85f, EmotionIntensity: 0.40f, AssetAvailability: 0.85f, CostCeilingUsd: 5.00m), // → BlenderParametric
            new SceneIntel(3, Complexity: 0.50f, EmotionIntensity: 0.50f, AssetAvailability: 0.60f, CostCeilingUsd: 2.00m), // → Parallax2_5D
        };
        var plan = planner.Plan(System.Guid.NewGuid(), scenes);
        var profile = JobRenderModeProfiler.Build(plan);

        profile.TotalSceneCount.Should().Be(3);
        profile.BlenderSceneCount.Should().Be(1);
        profile.WeightedFullRenderMs.Should().BeGreaterThan(0);

        // Plug into ETA.
        var verdict = new AssetReuseVerdict(
            new AssetRequirement("s1", "background"),
            AssetReuseDecision.Reuse,
            new AssetCandidate("a", 0.95, 0.90, false),
            0.925, "reuse");
        var readiness = AssetReuseEngine.Rollup(new[] { verdict });

        var eta = EtaCalculator.Estimate(new JobEtaInput(
            readiness,
            BlenderJobCount: profile.BlenderSceneCount,
            MsForFullRender: profile.WeightedFullRenderMs));

        eta.BlenderCostMs.Should().Be(profile.BlenderSceneCount * 90_000);
        eta.RenderCostMs.Should().Be(profile.WeightedFullRenderMs);
        eta.IsRenderable.Should().BeTrue();
    }
}
