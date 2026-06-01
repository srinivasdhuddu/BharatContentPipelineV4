using System;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>Innovation 5.6 — Scene-Aware Render Mode Selector locked properties.</summary>
public class RenderModeSelectorTests
{
    private static SceneFeatures NewsTalkingHead() => new(
        CharacterCount: 1, HasMotion: false,
        RealismLevel: SceneRealismLevel.Low, StyleHint: SceneStyleHint.News,
        BudgetPriority: BudgetPriority.Cost, TimeConstraint: TimeConstraint.Fast);

    private static SceneFeatures CinematicMidBudget() => new(
        CharacterCount: 2, HasMotion: true,
        RealismLevel: SceneRealismLevel.Medium, StyleHint: SceneStyleHint.Cinematic,
        BudgetPriority: BudgetPriority.Balanced, TimeConstraint: TimeConstraint.Normal);

    private static SceneFeatures MythologicalBigScene() => new(
        CharacterCount: 5, HasMotion: true,
        RealismLevel: SceneRealismLevel.High, StyleHint: SceneStyleHint.Mythological,
        BudgetPriority: BudgetPriority.Quality, TimeConstraint: TimeConstraint.None);

    private static SceneFeatures BareStaticIllustration() => new(
        CharacterCount: 0, HasMotion: false,
        RealismLevel: SceneRealismLevel.Low, StyleHint: SceneStyleHint.Educational,
        BudgetPriority: BudgetPriority.Cost, TimeConstraint: TimeConstraint.Fast);

    [Fact]
    public void News_talking_head_does_not_pick_blender()
    {
        var rec = RenderModeSelector.Select(NewsTalkingHead());
        Assert.NotEqual(RenderMode.BlenderParametric, rec.RecommendedMode);
        Assert.NotEqual(RenderMode.BlenderAutoDirected, rec.RecommendedMode);
    }

    [Fact]
    public void Bare_static_illustration_recommends_slideshow()
    {
        var rec = RenderModeSelector.Select(BareStaticIllustration());
        Assert.Equal(RenderMode.Slideshow, rec.RecommendedMode);
    }

    [Fact]
    public void Cinematic_mid_budget_recommends_2_5D()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.Equal(RenderMode.Parallax2_5D, rec.RecommendedMode);
    }

    [Fact]
    public void Mythological_big_scene_recommends_blender_auto_directed()
    {
        var rec = RenderModeSelector.Select(MythologicalBigScene());
        Assert.Equal(RenderMode.BlenderAutoDirected, rec.RecommendedMode);
    }

    [Fact]
    public void Recommendation_includes_all_four_modes()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.Equal(4, rec.RankedScores.Count);
        var modes = rec.RankedScores.Select(s => s.Mode).ToArray();
        Assert.Contains(RenderMode.Slideshow, modes);
        Assert.Contains(RenderMode.Parallax2_5D, modes);
        Assert.Contains(RenderMode.BlenderParametric, modes);
        Assert.Contains(RenderMode.BlenderAutoDirected, modes);
    }

    [Fact]
    public void Ranked_scores_descending()
    {
        var rec = RenderModeSelector.Select(MythologicalBigScene());
        for (int i = 0; i < rec.RankedScores.Count - 1; i++)
            Assert.True(rec.RankedScores[i].Score >= rec.RankedScores[i + 1].Score);
    }

    [Fact]
    public void Top_score_matches_recommended_mode()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.Equal(rec.RecommendedMode, rec.RankedScores[0].Mode);
    }

    [Fact]
    public void All_scores_in_zero_one()
    {
        var rec = RenderModeSelector.Select(MythologicalBigScene());
        Assert.All(rec.RankedScores, s => Assert.InRange(s.Score, 0.0, 1.0));
    }

    [Fact]
    public void Confidence_is_top_minus_second_clamped()
    {
        var rec = RenderModeSelector.Select(NewsTalkingHead());
        var expected = Math.Clamp(rec.RankedScores[0].Score - rec.RankedScores[1].Score, 0.0, 1.0);
        Assert.Equal(expected, rec.Confidence, precision: 9);
    }

    [Fact]
    public void Confidence_non_negative()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.True(rec.Confidence >= 0.0);
    }

    [Fact]
    public void Each_score_has_reasoning()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.All(rec.RankedScores, s => Assert.False(string.IsNullOrWhiteSpace(s.Reasoning)));
    }

    [Fact]
    public void Reasoning_mentions_realism()
    {
        var rec = RenderModeSelector.Select(MythologicalBigScene());
        var blenderAuto = rec.RankedScores.First(s => s.Mode == RenderMode.BlenderAutoDirected);
        Assert.Contains("High", blenderAuto.Reasoning);
    }

    [Fact]
    public void Increasing_chars_monotonically_raises_blender_parametric()
    {
        double prev = -1.0;
        for (int chars = 0; chars <= 5; chars++)
        {
            var f = new SceneFeatures(chars, true, SceneRealismLevel.High, SceneStyleHint.Cinematic, BudgetPriority.Quality, TimeConstraint.None);
            var rec = RenderModeSelector.Select(f);
            var bp = rec.RankedScores.First(s => s.Mode == RenderMode.BlenderParametric);
            Assert.True(bp.Score >= prev);
            prev = bp.Score;
        }
    }

    [Fact]
    public void Motion_lowers_slideshow()
    {
        var staticF = new SceneFeatures(0, false, SceneRealismLevel.Low, SceneStyleHint.News, BudgetPriority.Cost, TimeConstraint.Fast);
        var motionF = staticF with { HasMotion = true };
        var staticS = RenderModeSelector.Select(staticF).RankedScores.First(s => s.Mode == RenderMode.Slideshow).Score;
        var motionS = RenderModeSelector.Select(motionF).RankedScores.First(s => s.Mode == RenderMode.Slideshow).Score;
        Assert.True(staticS > motionS);
    }

    [Fact]
    public void High_realism_lowers_slideshow_raises_blender()
    {
        var lowR = new SceneFeatures(2, true, SceneRealismLevel.Low, SceneStyleHint.Cinematic, BudgetPriority.Balanced, TimeConstraint.Normal);
        var highR = lowR with { RealismLevel = SceneRealismLevel.High };
        Assert.True(RenderModeSelector.Select(lowR).RankedScores.First(s => s.Mode == RenderMode.Slideshow).Score
            > RenderModeSelector.Select(highR).RankedScores.First(s => s.Mode == RenderMode.Slideshow).Score);
        Assert.True(RenderModeSelector.Select(highR).RankedScores.First(s => s.Mode == RenderMode.BlenderParametric).Score
            > RenderModeSelector.Select(lowR).RankedScores.First(s => s.Mode == RenderMode.BlenderParametric).Score);
    }

    [Fact]
    public void Cost_priority_lowers_blender_vs_quality()
    {
        var cost = new SceneFeatures(3, true, SceneRealismLevel.High, SceneStyleHint.Cinematic, BudgetPriority.Cost, TimeConstraint.Normal);
        var quality = cost with { BudgetPriority = BudgetPriority.Quality };
        Assert.True(RenderModeSelector.Select(quality).RankedScores.First(s => s.Mode == RenderMode.BlenderParametric).Score
            > RenderModeSelector.Select(cost).RankedScores.First(s => s.Mode == RenderMode.BlenderParametric).Score);
    }

    [Fact]
    public void Fast_lowers_blender_auto_directed()
    {
        var fast = new SceneFeatures(3, true, SceneRealismLevel.High, SceneStyleHint.Mythological, BudgetPriority.Quality, TimeConstraint.Fast);
        var none = fast with { TimeConstraint = TimeConstraint.None };
        Assert.True(RenderModeSelector.Select(none).RankedScores.First(s => s.Mode == RenderMode.BlenderAutoDirected).Score
            > RenderModeSelector.Select(fast).RankedScores.First(s => s.Mode == RenderMode.BlenderAutoDirected).Score);
    }

    [Fact]
    public void Mythological_boosts_blender_auto_vs_news()
    {
        var myth = new SceneFeatures(3, true, SceneRealismLevel.High, SceneStyleHint.Mythological, BudgetPriority.Quality, TimeConstraint.None);
        var news = myth with { StyleHint = SceneStyleHint.News };
        Assert.True(RenderModeSelector.Select(myth).RankedScores.First(s => s.Mode == RenderMode.BlenderAutoDirected).Score
            > RenderModeSelector.Select(news).RankedScores.First(s => s.Mode == RenderMode.BlenderAutoDirected).Score);
    }

    [Fact]
    public void Cinematic_style_boosts_2_5D_vs_news()
    {
        var cinema = CinematicMidBudget();
        var news = cinema with { StyleHint = SceneStyleHint.News };
        Assert.True(RenderModeSelector.Select(cinema).RankedScores.First(s => s.Mode == RenderMode.Parallax2_5D).Score
            > RenderModeSelector.Select(news).RankedScores.First(s => s.Mode == RenderMode.Parallax2_5D).Score);
    }

    [Fact]
    public void Negative_chars_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFeatures(
            -1, false, SceneRealismLevel.Low, SceneStyleHint.News, BudgetPriority.Cost, TimeConstraint.Fast));
    }

    [Fact]
    public void Null_features_throws()
    {
        Assert.Throws<ArgumentNullException>(() => RenderModeSelector.Select(null!));
    }

    [Fact]
    public void Out_of_range_baseline_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderModeSelectorPolicy(SlideshowBaseline: 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderModeSelectorPolicy(Parallax2_5DBaseline: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderModeSelectorPolicy(BlenderParametricBaseline: 2.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RenderModeSelectorPolicy(BlenderAutoDirectedBaseline: -0.5));
    }

    [Fact]
    public void Custom_policy_can_force_2_5D_on_news_scene()
    {
        var p = new RenderModeSelectorPolicy(SlideshowBaseline: 0.0, Parallax2_5DBaseline: 1.0, BlenderParametricBaseline: 0.0, BlenderAutoDirectedBaseline: 0.0);
        var rec = RenderModeSelector.Select(NewsTalkingHead(), p);
        Assert.Equal(RenderMode.Parallax2_5D, rec.RecommendedMode);
    }

    [Fact]
    public void Applied_policy_echoed()
    {
        var custom = new RenderModeSelectorPolicy(0.42, 0.42, 0.42, 0.42);
        var rec = RenderModeSelector.Select(CinematicMidBudget(), custom);
        Assert.Same(custom, rec.AppliedPolicy);
    }

    [Fact]
    public void Default_policy_when_none()
    {
        var rec = RenderModeSelector.Select(CinematicMidBudget());
        Assert.Same(RenderModeSelectorPolicy.Default, rec.AppliedPolicy);
    }

    [Fact]
    public void Deterministic_identical_calls()
    {
        var f = CinematicMidBudget();
        var a = RenderModeSelector.Select(f);
        var b = RenderModeSelector.Select(f);
        Assert.Equal(a.RecommendedMode, b.RecommendedMode);
        Assert.Equal(a.Confidence, b.Confidence, precision: 9);
        Assert.Equal(a.RankedScores.Select(s => s.Mode), b.RankedScores.Select(s => s.Mode));
    }
}
