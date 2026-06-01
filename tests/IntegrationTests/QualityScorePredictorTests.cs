using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7 — Quality Score Predictor locked properties.
/// Pure planner; no DI, no I/O, no DB.
/// </summary>
public class QualityScorePredictorTests
{
    private static QualityFeatures GoodCinematicFit() => new(
        ChosenMode: RenderMode.Parallax2_5D,
        CharacterCount: 2,
        HasMotion: true,
        RealismLevel: SceneRealismLevel.Medium,
        StyleHint: SceneStyleHint.Cinematic,
        BudgetPriority: BudgetPriority.Balanced,
        TimeConstraint: TimeConstraint.Normal,
        RequiredAssetCount: 5,
        AvailableAssetCount: 5,
        ScriptLengthChars: 1200,
        PromptClarityScore: 0.85);

    private static QualityFeatures BadModeChoice() => new(
        ChosenMode: RenderMode.Slideshow,
        CharacterCount: 5,
        HasMotion: true,
        RealismLevel: SceneRealismLevel.High,
        StyleHint: SceneStyleHint.Mythological,
        BudgetPriority: BudgetPriority.Quality,
        TimeConstraint: TimeConstraint.None,
        RequiredAssetCount: 10,
        AvailableAssetCount: 4,
        ScriptLengthChars: 50,
        PromptClarityScore: 0.30);

    private static QualityFeatures EmptyAssets() => GoodCinematicFit() with
    {
        RequiredAssetCount = 10,
        AvailableAssetCount = 0
    };

    [Fact]
    public void Good_cinematic_fit_predicts_high_quality()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.True(pred.ExpectedScore >= 0.65, $"expected ≥0.65, got {pred.ExpectedScore}");
    }

    [Fact]
    public void Bad_mode_choice_predicts_low_quality()
    {
        var pred = QualityScorePredictor.Predict(BadModeChoice());
        Assert.True(pred.ExpectedScore < 0.5, $"expected <0.5, got {pred.ExpectedScore}");
    }

    [Fact]
    public void Score_is_in_zero_one_range()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.InRange(pred.ExpectedScore, 0.0, 1.0);
    }

    [Fact]
    public void Confidence_is_in_zero_one_range()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.InRange(pred.Confidence, 0.0, 1.0);
    }

    [Fact]
    public void Five_components_always_returned()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.Equal(5, pred.Components.Count);
        var names = pred.Components.Select(c => c.Name).ToHashSet();
        Assert.Contains("ModeFit", names);
        Assert.Contains("AssetCoverage", names);
        Assert.Contains("HistoricalSimilar", names);
        Assert.Contains("ComplexityHandling", names);
        Assert.Contains("InputDataQuality", names);
    }

    [Fact]
    public void All_component_scores_in_zero_one_range()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.All(pred.Components, c => Assert.InRange(c.Score, 0.0, 1.0));
    }

    [Fact]
    public void Each_component_has_non_empty_reasoning()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.All(pred.Components, c => Assert.False(string.IsNullOrWhiteSpace(c.Reasoning)));
    }

    [Fact]
    public void Empty_assets_significantly_drops_score()
    {
        var good = QualityScorePredictor.Predict(GoodCinematicFit()).ExpectedScore;
        var empty = QualityScorePredictor.Predict(EmptyAssets()).ExpectedScore;
        Assert.True(empty < good - 0.10, $"empty {empty} should be ≥0.10 lower than good {good}");
    }

    [Fact]
    public void Asset_coverage_component_reflects_ratio()
    {
        var f = GoodCinematicFit() with { RequiredAssetCount = 10, AvailableAssetCount = 5 };
        var pred = QualityScorePredictor.Predict(f);
        var ac = pred.Components.First(c => c.Name == "AssetCoverage");
        Assert.Equal(0.5, ac.Score, precision: 9);
    }

    [Fact]
    public void Zero_required_assets_gives_full_coverage_no_signal()
    {
        var f = GoodCinematicFit() with { RequiredAssetCount = 0, AvailableAssetCount = 0 };
        var pred = QualityScorePredictor.Predict(f);
        var ac = pred.Components.First(c => c.Name == "AssetCoverage");
        Assert.Equal(1.0, ac.Score, precision: 9);
        Assert.False(ac.HasSignal);
    }

    [Fact]
    public void Historical_signal_with_enough_samples_overrides_neutral_prior()
    {
        var history = Enumerable.Range(0, 5).Select(_ => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.95)).ToArray();
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), history: history);
        var hist = pred.Components.First(c => c.Name == "HistoricalSimilar");
        Assert.True(hist.HasSignal);
        Assert.Equal(0.95, hist.Score, precision: 9);
    }

    [Fact]
    public void Historical_signal_below_threshold_falls_back_to_neutral()
    {
        var history = new[]
        {
            new HistoricalOutcomeSample(RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.95),
        };
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), history: history);
        var hist = pred.Components.First(c => c.Name == "HistoricalSimilar");
        Assert.False(hist.HasSignal);
        Assert.Equal(0.6, hist.Score, precision: 9);
    }

    [Fact]
    public void Confidence_increases_with_historical_sample_count()
    {
        var smallHistory = Enumerable.Range(0, 3).Select(_ => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.80)).ToArray();
        var bigHistory = Enumerable.Range(0, 30).Select(_ => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.80)).ToArray();
        var lowConf = QualityScorePredictor.Predict(GoodCinematicFit(), history: smallHistory).Confidence;
        var highConf = QualityScorePredictor.Predict(GoodCinematicFit(), history: bigHistory).Confidence;
        Assert.True(highConf > lowConf);
    }

    [Fact]
    public void Historical_sample_count_is_echoed()
    {
        var history = Enumerable.Range(0, 7).Select(_ => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.80)).ToArray();
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), history: history);
        Assert.Equal(7, pred.HistoricalSampleCount);
    }

    [Fact]
    public void Different_mode_history_does_not_count_as_similar()
    {
        var history = Enumerable.Range(0, 10).Select(_ => new HistoricalOutcomeSample(
            RenderMode.BlenderAutoDirected, SceneStyleHint.Mythological, 0.95)).ToArray();
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), history: history);
        var hist = pred.Components.First(c => c.Name == "HistoricalSimilar");
        Assert.False(hist.HasSignal);
    }

    [Fact]
    public void Quality_band_excellent_for_top_scores()
    {
        var history = Enumerable.Range(0, 30).Select(_ => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.99)).ToArray();
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), history: history);
        Assert.Equal(QualityBand.Excellent, pred.Band);
    }

    [Fact]
    public void Quality_band_poor_for_bottom_scores()
    {
        var pred = QualityScorePredictor.Predict(BadModeChoice());
        Assert.Equal(QualityBand.Poor, pred.Band);
    }

    [Fact]
    public void Short_script_lowers_input_data_quality()
    {
        var good = GoodCinematicFit();
        var shortScript = good with { ScriptLengthChars = 50 };
        var goodIDQ = QualityScorePredictor.Predict(good).Components.First(c => c.Name == "InputDataQuality").Score;
        var shortIDQ = QualityScorePredictor.Predict(shortScript).Components.First(c => c.Name == "InputDataQuality").Score;
        Assert.True(shortIDQ < goodIDQ);
    }

    [Fact]
    public void Zero_script_chars_gives_no_signal_input_quality()
    {
        var f = GoodCinematicFit() with { ScriptLengthChars = 0 };
        var pred = QualityScorePredictor.Predict(f);
        var idq = pred.Components.First(c => c.Name == "InputDataQuality");
        Assert.False(idq.HasSignal);
    }

    [Fact]
    public void Low_prompt_clarity_lowers_input_data_quality()
    {
        var good = GoodCinematicFit();
        var unclear = good with { PromptClarityScore = 0.1 };
        var goodIDQ = QualityScorePredictor.Predict(good).Components.First(c => c.Name == "InputDataQuality").Score;
        var unclearIDQ = QualityScorePredictor.Predict(unclear).Components.First(c => c.Name == "InputDataQuality").Score;
        Assert.True(unclearIDQ < goodIDQ);
    }

    [Fact]
    public void Slideshow_for_complex_scene_drops_complexity_handling()
    {
        var slideshow = GoodCinematicFit() with { ChosenMode = RenderMode.Slideshow, CharacterCount = 5, RealismLevel = SceneRealismLevel.High };
        var pred = QualityScorePredictor.Predict(slideshow);
        var ch = pred.Components.First(c => c.Name == "ComplexityHandling");
        Assert.True(ch.Score < 0.5);
    }

    [Fact]
    public void Blender_auto_directed_handles_complex_scenes_well()
    {
        var blender = GoodCinematicFit() with { ChosenMode = RenderMode.BlenderAutoDirected, CharacterCount = 5, RealismLevel = SceneRealismLevel.High };
        var pred = QualityScorePredictor.Predict(blender);
        var ch = pred.Components.First(c => c.Name == "ComplexityHandling");
        Assert.True(ch.Score >= 0.85);
    }

    [Fact]
    public void Mode_fit_for_chosen_mode_reflects_recommender_score()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        var mf = pred.Components.First(c => c.Name == "ModeFit");
        Assert.True(mf.HasSignal);
        Assert.True(mf.Score > 0.5);
    }

    [Fact]
    public void Custom_policy_can_zero_out_a_component_weight()
    {
        var policy = new QualityScorePolicy(
            ModeFitWeight: 0.0,
            AssetCoverageWeight: 1.0,
            HistoricalSimilarWeight: 0.0,
            ComplexityHandlingWeight: 0.0,
            InputDataQualityWeight: 0.0);
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), policy);
        Assert.Equal(1.0, pred.ExpectedScore, precision: 9);
    }

    [Fact]
    public void All_zero_weights_gives_zero_score()
    {
        var policy = new QualityScorePolicy(0, 0, 0, 0, 0);
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), policy);
        Assert.Equal(0.0, pred.ExpectedScore, precision: 9);
    }

    [Fact]
    public void Applied_policy_is_echoed()
    {
        var custom = new QualityScorePolicy(0.4, 0.3, 0.1, 0.1, 0.1);
        var pred = QualityScorePredictor.Predict(GoodCinematicFit(), custom);
        Assert.Same(custom, pred.AppliedPolicy);
    }

    [Fact]
    public void Default_policy_used_when_none_supplied()
    {
        var pred = QualityScorePredictor.Predict(GoodCinematicFit());
        Assert.Same(QualityScorePolicy.Default, pred.AppliedPolicy);
    }

    [Fact]
    public void Two_calls_with_identical_inputs_produce_identical_outputs()
    {
        var f = GoodCinematicFit();
        var a = QualityScorePredictor.Predict(f);
        var b = QualityScorePredictor.Predict(f);
        Assert.Equal(a.ExpectedScore, b.ExpectedScore, precision: 9);
        Assert.Equal(a.Confidence, b.Confidence, precision: 9);
        Assert.Equal(a.Band, b.Band);
    }

    [Fact]
    public void Negative_character_count_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityFeatures(
            RenderMode.Parallax2_5D, -1, false, SceneRealismLevel.Low, SceneStyleHint.News,
            BudgetPriority.Cost, TimeConstraint.Fast, 0, 0, 0, 0));
    }

    [Fact]
    public void Available_exceeding_required_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityFeatures(
            RenderMode.Parallax2_5D, 1, false, SceneRealismLevel.Low, SceneStyleHint.News,
            BudgetPriority.Cost, TimeConstraint.Fast, 5, 6, 100, 0.5));
    }

    [Fact]
    public void Out_of_range_clarity_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityFeatures(
            RenderMode.Parallax2_5D, 1, false, SceneRealismLevel.Low, SceneStyleHint.News,
            BudgetPriority.Cost, TimeConstraint.Fast, 0, 0, 100, 1.5));
    }

    [Fact]
    public void Out_of_range_observed_quality_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HistoricalOutcomeSample(
            RenderMode.Parallax2_5D, SceneStyleHint.News, 1.5));
    }

    [Fact]
    public void Negative_weight_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QualityScorePolicy(ModeFitWeight: -0.1));
    }

    [Fact]
    public void Null_features_throws()
    {
        Assert.Throws<ArgumentNullException>(() => QualityScorePredictor.Predict(null!));
    }

    [Fact]
    public void Confidence_higher_when_all_signals_present()
    {
        var goodWithHistory = QualityScorePredictor.Predict(
            GoodCinematicFit(),
            history: Enumerable.Range(0, 30).Select(_ => new HistoricalOutcomeSample(
                RenderMode.Parallax2_5D, SceneStyleHint.Cinematic, 0.80)).ToArray()).Confidence;
        var goodNoHistory = QualityScorePredictor.Predict(GoodCinematicFit()).Confidence;
        Assert.True(goodWithHistory > goodNoHistory);
    }
}
