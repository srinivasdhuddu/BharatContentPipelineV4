using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Innovation 5.7 — Per-Job Quality Score Predictor.
///
/// Pure deterministic predictor: given a candidate job's features and historical
/// outcome telemetry, predicts an expected quality score in [0..1] with confidence
/// and per-signal reasoning. Mirror image of 5.5e <see cref="RenderRiskScorer"/>:
/// risk predicts P(failure); quality predicts E(quality | success).
///
/// Together with 5.5e and 5.6 forms the cognitive lab's outcome-forecasting trio:
/// "what engine?" (5.6) + "what's the failure risk?" (5.5e) + "what's the expected quality?" (5.7).
///
/// Pure SharedLibrary; no I/O, no DI, no DB. ML.NET-replaceable behind the same
/// input/output surface.
/// </summary>
public static class QualityScorePredictor
{
    /// <summary>Predicts the expected quality score for a job in [0..1] with reasoning.</summary>
    public static QualityScorePrediction Predict(
        QualityFeatures features,
        QualityScorePolicy? policy = null,
        IReadOnlyList<HistoricalOutcomeSample>? history = null)
    {
        ArgumentNullException.ThrowIfNull(features);
        policy ??= QualityScorePolicy.Default;
        history ??= Array.Empty<HistoricalOutcomeSample>();

        var modeFit = ScoreModeFit(features);
        var assetCoverage = ScoreAssetCoverage(features);
        var historical = ScoreHistoricalSimilar(features, history, policy);
        var complexity = ScoreComplexityHandling(features);
        var dataQuality = ScoreInputDataQuality(features, policy);

        var components = new[] { modeFit, assetCoverage, historical, complexity, dataQuality };

        // Weighted sum, weights normalised to their sum.
        double totalWeight =
            policy.ModeFitWeight +
            policy.AssetCoverageWeight +
            policy.HistoricalSimilarWeight +
            policy.ComplexityHandlingWeight +
            policy.InputDataQualityWeight;

        double weighted =
            modeFit.Score * policy.ModeFitWeight +
            assetCoverage.Score * policy.AssetCoverageWeight +
            historical.Score * policy.HistoricalSimilarWeight +
            complexity.Score * policy.ComplexityHandlingWeight +
            dataQuality.Score * policy.InputDataQualityWeight;

        double normalised = totalWeight > 0 ? weighted / totalWeight : 0.0;
        double finalScore = Math.Clamp(normalised, 0.0, 1.0);

        // Confidence: how many components had real signal × historical sample density.
        int realSignals = components.Count(c => c.HasSignal);
        double signalShare = realSignals / 5.0;
        double historicalConfidence = Math.Min(history.Count / (double)policy.MinHistoricalSamplesForFullConfidence, 1.0);
        double confidence = Math.Clamp(0.4 * signalShare + 0.6 * historicalConfidence, 0.0, 1.0);

        var band = finalScore switch
        {
            < 0.4 => QualityBand.Poor,
            < 0.65 => QualityBand.Acceptable,
            < 0.85 => QualityBand.Good,
            _ => QualityBand.Excellent,
        };

        return new QualityScorePrediction(
            ExpectedScore: finalScore,
            Band: band,
            Confidence: confidence,
            Components: components,
            HistoricalSampleCount: history.Count,
            AppliedPolicy: policy);
    }

    // --- per-component scorers ---

    private static QualityComponent ScoreModeFit(QualityFeatures f)
    {
        // Reuse 5.6's mode-fit logic: how well does the chosen mode fit the scene?
        var sceneFeatures = new SceneFeatures(
            CharacterCount: f.CharacterCount,
            HasMotion: f.HasMotion,
            RealismLevel: f.RealismLevel,
            StyleHint: f.StyleHint,
            BudgetPriority: f.BudgetPriority,
            TimeConstraint: f.TimeConstraint);
        var rec = RenderModeSelector.Select(sceneFeatures);
        var chosen = rec.RankedScores.FirstOrDefault(s => s.Mode == f.ChosenMode);
        if (chosen is null)
            return new QualityComponent("ModeFit", 0.5, false, "no fit data for chosen mode");

        return new QualityComponent("ModeFit", chosen.Score, true,
            $"chosen={f.ChosenMode}; fit={chosen.Score:F2}; recommender-top={rec.RecommendedMode}");
    }

    private static QualityComponent ScoreAssetCoverage(QualityFeatures f)
    {
        if (f.RequiredAssetCount <= 0)
            return new QualityComponent("AssetCoverage", 1.0, false, "no assets required");

        double coverage = (double)f.AvailableAssetCount / f.RequiredAssetCount;
        coverage = Math.Clamp(coverage, 0.0, 1.0);
        return new QualityComponent("AssetCoverage", coverage, true,
            $"{f.AvailableAssetCount}/{f.RequiredAssetCount} assets available ({coverage:P0})");
    }

    private static QualityComponent ScoreHistoricalSimilar(
        QualityFeatures f,
        IReadOnlyList<HistoricalOutcomeSample> history,
        QualityScorePolicy p)
    {
        var similar = history
            .Where(h => h.ChosenMode == f.ChosenMode && h.StyleHint == f.StyleHint)
            .ToArray();

        if (similar.Length < p.MinSimilarHistoricalSamples)
            return new QualityComponent("HistoricalSimilar", 0.6, false,
                $"only {similar.Length} similar samples (need {p.MinSimilarHistoricalSamples}); using neutral prior");

        double avg = similar.Average(s => s.ObservedQuality);
        return new QualityComponent("HistoricalSimilar", Math.Clamp(avg, 0.0, 1.0), true,
            $"{similar.Length} similar samples avg quality {avg:F2}");
    }

    private static QualityComponent ScoreComplexityHandling(QualityFeatures f)
    {
        // Per-mode headroom for the scene complexity (chars + realism).
        double headroom = f.ChosenMode switch
        {
            RenderMode.Slideshow when f.CharacterCount <= 1 && f.RealismLevel == SceneRealismLevel.Low => 0.95,
            RenderMode.Slideshow => 0.30,
            RenderMode.Parallax2_5D when f.CharacterCount <= 3 && f.RealismLevel != SceneRealismLevel.High => 0.90,
            RenderMode.Parallax2_5D when f.RealismLevel == SceneRealismLevel.High => 0.60,
            RenderMode.Parallax2_5D => 0.50,
            RenderMode.BlenderParametric => 0.85,
            RenderMode.BlenderAutoDirected => 0.90,
            _ => 0.50
        };
        return new QualityComponent("ComplexityHandling", headroom, true,
            $"mode={f.ChosenMode}; chars={f.CharacterCount}; realism={f.RealismLevel}; headroom={headroom:F2}");
    }

    private static QualityComponent ScoreInputDataQuality(QualityFeatures f, QualityScorePolicy p)
    {
        if (f.ScriptLengthChars <= 0)
            return new QualityComponent("InputDataQuality", 0.3, false, "no script provided");

        double lengthFit;
        if (f.ScriptLengthChars < p.MinHealthyScriptChars)
            lengthFit = (double)f.ScriptLengthChars / p.MinHealthyScriptChars * 0.7;
        else if (f.ScriptLengthChars > p.MaxHealthyScriptChars)
            lengthFit = Math.Max(0.5, 1.0 - (f.ScriptLengthChars - p.MaxHealthyScriptChars) / (double)p.MaxHealthyScriptChars);
        else
            lengthFit = 1.0;

        double clarity = Math.Clamp(f.PromptClarityScore, 0.0, 1.0);
        double combined = (lengthFit + clarity) / 2.0;
        return new QualityComponent("InputDataQuality", combined, true,
            $"length={f.ScriptLengthChars}ch (fit={lengthFit:F2}); clarity={clarity:F2}");
    }
}

/// <summary>Caller-supplied features for quality prediction.</summary>
public sealed record QualityFeatures(
    RenderMode ChosenMode,
    int CharacterCount,
    bool HasMotion,
    SceneRealismLevel RealismLevel,
    SceneStyleHint StyleHint,
    BudgetPriority BudgetPriority,
    TimeConstraint TimeConstraint,
    int RequiredAssetCount,
    int AvailableAssetCount,
    int ScriptLengthChars,
    double PromptClarityScore)
{
    public int CharacterCount { get; init; } = CharacterCount >= 0
        ? CharacterCount : throw new ArgumentOutOfRangeException(nameof(CharacterCount));
    public int RequiredAssetCount { get; init; } = RequiredAssetCount >= 0
        ? RequiredAssetCount : throw new ArgumentOutOfRangeException(nameof(RequiredAssetCount));
    public int AvailableAssetCount { get; init; } = ValidateAvail(AvailableAssetCount, RequiredAssetCount);
    public int ScriptLengthChars { get; init; } = ScriptLengthChars >= 0
        ? ScriptLengthChars : throw new ArgumentOutOfRangeException(nameof(ScriptLengthChars));
    public double PromptClarityScore { get; init; } = PromptClarityScore is >= 0 and <= 1
        ? PromptClarityScore : throw new ArgumentOutOfRangeException(nameof(PromptClarityScore));

    private static int ValidateAvail(int avail, int required)
    {
        if (avail < 0) throw new ArgumentOutOfRangeException(nameof(avail));
        if (required > 0 && avail > required)
            throw new ArgumentOutOfRangeException(nameof(avail), "Cannot exceed required count.");
        return avail;
    }
}

/// <summary>Historical job outcome for similarity-based prior.</summary>
public sealed record HistoricalOutcomeSample(
    RenderMode ChosenMode,
    SceneStyleHint StyleHint,
    double ObservedQuality)
{
    public double ObservedQuality { get; init; } = ObservedQuality is >= 0 and <= 1
        ? ObservedQuality
        : throw new ArgumentOutOfRangeException(nameof(ObservedQuality));
}

/// <summary>Per-component score with name, value [0..1], whether it had real signal, and reasoning.</summary>
public sealed record QualityComponent(string Name, double Score, bool HasSignal, string Reasoning);

/// <summary>Final prediction surface.</summary>
public sealed record QualityScorePrediction(
    double ExpectedScore,
    QualityBand Band,
    double Confidence,
    IReadOnlyList<QualityComponent> Components,
    int HistoricalSampleCount,
    QualityScorePolicy AppliedPolicy);

public enum QualityBand { Poor = 0, Acceptable = 1, Good = 2, Excellent = 3 }

/// <summary>Operator-tunable policy for quality scoring.</summary>
public sealed record QualityScorePolicy(
    double ModeFitWeight = 0.25,
    double AssetCoverageWeight = 0.25,
    double HistoricalSimilarWeight = 0.20,
    double ComplexityHandlingWeight = 0.15,
    double InputDataQualityWeight = 0.15,
    int MinSimilarHistoricalSamples = 3,
    int MinHistoricalSamplesForFullConfidence = 20,
    int MinHealthyScriptChars = 200,
    int MaxHealthyScriptChars = 5000)
{
    public static QualityScorePolicy Default { get; } = new();

    public double ModeFitWeight { get; init; } = ModeFitWeight >= 0 ? ModeFitWeight : throw new ArgumentOutOfRangeException(nameof(ModeFitWeight));
    public double AssetCoverageWeight { get; init; } = AssetCoverageWeight >= 0 ? AssetCoverageWeight : throw new ArgumentOutOfRangeException(nameof(AssetCoverageWeight));
    public double HistoricalSimilarWeight { get; init; } = HistoricalSimilarWeight >= 0 ? HistoricalSimilarWeight : throw new ArgumentOutOfRangeException(nameof(HistoricalSimilarWeight));
    public double ComplexityHandlingWeight { get; init; } = ComplexityHandlingWeight >= 0 ? ComplexityHandlingWeight : throw new ArgumentOutOfRangeException(nameof(ComplexityHandlingWeight));
    public double InputDataQualityWeight { get; init; } = InputDataQualityWeight >= 0 ? InputDataQualityWeight : throw new ArgumentOutOfRangeException(nameof(InputDataQualityWeight));
    public int MinSimilarHistoricalSamples { get; init; } = MinSimilarHistoricalSamples >= 0 ? MinSimilarHistoricalSamples : throw new ArgumentOutOfRangeException(nameof(MinSimilarHistoricalSamples));
    public int MinHistoricalSamplesForFullConfidence { get; init; } = MinHistoricalSamplesForFullConfidence > 0 ? MinHistoricalSamplesForFullConfidence : throw new ArgumentOutOfRangeException(nameof(MinHistoricalSamplesForFullConfidence));
    public int MinHealthyScriptChars { get; init; } = MinHealthyScriptChars > 0 ? MinHealthyScriptChars : throw new ArgumentOutOfRangeException(nameof(MinHealthyScriptChars));
    public int MaxHealthyScriptChars { get; init; } = MaxHealthyScriptChars > MinHealthyScriptChars ? MaxHealthyScriptChars : throw new ArgumentOutOfRangeException(nameof(MaxHealthyScriptChars));
}
