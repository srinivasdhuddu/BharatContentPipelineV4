using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Innovation 5.6 — Scene-Aware Render Mode Selector.
///
/// PURE, deterministic, ML.NET-free, calibration-ready scorer that ranks ALL four
/// render engines (<see cref="RenderMode.Slideshow"/>, <see cref="RenderMode.Parallax2_5D"/>,
/// <see cref="RenderMode.BlenderParametric"/>, <see cref="RenderMode.BlenderAutoDirected"/>)
/// against caller-supplied scene features and produces a ranked recommendation
/// with confidence + per-mode reasoning.
///
/// Closes the gap left by 4.9 <see cref="RenderDecisionEngine"/> which answered
/// "reuse-or-fresh?" but never "which engine for fresh?". Pure SharedLibrary,
/// no I/O, no DI, no DB. Operator-tunable via <see cref="RenderModeSelectorPolicy"/>.
///
/// Replaceable by an ML.NET classifier later behind the same input/output surface
/// without disturbing any caller.
/// </summary>
public static class RenderModeSelector
{
    public static RenderModeRecommendation Select(
        SceneFeatures features,
        RenderModeSelectorPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(features);
        policy ??= RenderModeSelectorPolicy.Default;

        var slideshow = ScoreSlideshow(features, policy);
        var cinematic = ScoreParallax2_5D(features, policy);
        var blenderParam = ScoreBlenderParametric(features, policy);
        var blenderAuto = ScoreBlenderAutoDirected(features, policy);

        var scores = new List<RenderModeScore> { slideshow, cinematic, blenderParam, blenderAuto };
        var ranked = scores
            .OrderByDescending(s => s.Score)
            .ThenBy(s => (int)s.Mode)
            .ToArray();

        var top = ranked[0];
        var second = ranked[1];
        var confidence = Math.Clamp(top.Score - second.Score, 0.0, 1.0);

        return new RenderModeRecommendation(
            RecommendedMode: top.Mode,
            Confidence: confidence,
            RankedScores: ranked,
            AppliedPolicy: policy);
    }

    private static RenderModeScore ScoreSlideshow(SceneFeatures f, RenderModeSelectorPolicy p)
    {
        double score = p.SlideshowBaseline;
        var reasons = new List<string>();

        if (f.CharacterCount == 0) { score += 0.20; reasons.Add("zero characters"); }
        else if (f.CharacterCount == 1) { score += 0.05; reasons.Add("single character"); }
        else { score -= 0.10 * Math.Min(f.CharacterCount, 5); reasons.Add($"penalised for {f.CharacterCount} characters"); }

        if (!f.HasMotion) { score += 0.15; reasons.Add("static scene"); }
        else { score -= 0.20; reasons.Add("motion required (slideshow weak)"); }

        score += f.RealismLevel switch
        {
            SceneRealismLevel.Low => 0.15,
            SceneRealismLevel.Medium => -0.05,
            SceneRealismLevel.High => -0.25,
            _ => 0.0
        };
        reasons.Add($"realism={f.RealismLevel}");

        if (f.BudgetPriority == BudgetPriority.Cost) { score += 0.15; reasons.Add("cost-priority preferred"); }
        if (f.TimeConstraint == TimeConstraint.Fast) { score += 0.10; reasons.Add("fast turnaround"); }

        return new RenderModeScore(RenderMode.Slideshow, Clamp01(score), JoinReasons(reasons));
    }

    private static RenderModeScore ScoreParallax2_5D(SceneFeatures f, RenderModeSelectorPolicy p)
    {
        double score = p.Parallax2_5DBaseline;
        var reasons = new List<string>();

        if (f.CharacterCount >= 1 && f.CharacterCount <= 3) { score += 0.12; reasons.Add($"sweet-spot {f.CharacterCount} chars"); }
        else if (f.CharacterCount >= 4) { score -= 0.04 * (f.CharacterCount - 3); reasons.Add($"slight penalty {f.CharacterCount} chars"); }

        if (f.HasMotion) { score += 0.08; reasons.Add("motion supported via reference-chained edits"); }

        score += f.RealismLevel switch
        {
            SceneRealismLevel.Low => 0.05,
            SceneRealismLevel.Medium => 0.15,
            SceneRealismLevel.High => -0.08,
            _ => 0.0
        };
        reasons.Add($"realism={f.RealismLevel}");

        score += f.StyleHint switch
        {
            SceneStyleHint.Cinematic => 0.12,
            SceneStyleHint.Educational => 0.05,
            SceneStyleHint.News => 0.0,
            SceneStyleHint.Mythological => 0.08,
            _ => 0.0
        };
        reasons.Add($"style={f.StyleHint}");

        if (f.BudgetPriority == BudgetPriority.Balanced) { score += 0.08; reasons.Add("balanced budget fit"); }

        return new RenderModeScore(RenderMode.Parallax2_5D, Clamp01(score), JoinReasons(reasons));
    }

    private static RenderModeScore ScoreBlenderParametric(SceneFeatures f, RenderModeSelectorPolicy p)
    {
        double score = p.BlenderParametricBaseline;
        var reasons = new List<string>();

        if (f.CharacterCount >= 2) { score += 0.04 * Math.Min(f.CharacterCount, 5); reasons.Add($"strong with {f.CharacterCount} chars"); }
        else if (f.CharacterCount == 0) { score -= 0.20; reasons.Add("character-engine wasted on zero chars"); }

        if (f.HasMotion) { score += 0.12; reasons.Add("native rig animation"); }

        score += f.RealismLevel switch
        {
            SceneRealismLevel.Low => -0.20,
            SceneRealismLevel.Medium => 0.05,
            SceneRealismLevel.High => 0.15,
            _ => 0.0
        };
        reasons.Add($"realism={f.RealismLevel}");

        if (f.BudgetPriority == BudgetPriority.Quality) { score += 0.08; reasons.Add("quality-priority justifies cost"); }
        else if (f.BudgetPriority == BudgetPriority.Cost) { score -= 0.20; reasons.Add("expensive vs cost-priority"); }

        if (f.TimeConstraint == TimeConstraint.Fast) { score -= 0.20; reasons.Add("too slow for fast turnaround"); }

        return new RenderModeScore(RenderMode.BlenderParametric, Clamp01(score), JoinReasons(reasons));
    }

    private static RenderModeScore ScoreBlenderAutoDirected(SceneFeatures f, RenderModeSelectorPolicy p)
    {
        double score = p.BlenderAutoDirectedBaseline;
        var reasons = new List<string>();

        if (f.CharacterCount >= 2) { score += 0.05 * Math.Min(f.CharacterCount, 5); reasons.Add($"multi-char auto-blocking value with {f.CharacterCount}"); }
        else if (f.CharacterCount == 0) { score -= 0.25; reasons.Add("auto-director wasted on zero chars"); }

        if (f.HasMotion) { score += 0.12; reasons.Add("auto-directed motion blocking"); }

        score += f.RealismLevel switch
        {
            SceneRealismLevel.Low => -0.25,
            SceneRealismLevel.Medium => 0.0,
            SceneRealismLevel.High => 0.18,
            _ => 0.0
        };
        reasons.Add($"realism={f.RealismLevel}");

        score += f.StyleHint switch
        {
            SceneStyleHint.Cinematic => 0.15,
            SceneStyleHint.Mythological => 0.15,
            SceneStyleHint.Educational => -0.10,
            SceneStyleHint.News => -0.15,
            _ => 0.0
        };
        reasons.Add($"style={f.StyleHint}");

        if (f.BudgetPriority == BudgetPriority.Quality) { score += 0.08; reasons.Add("quality-priority"); }
        else if (f.BudgetPriority == BudgetPriority.Cost) { score -= 0.25; reasons.Add("most expensive mode"); }

        if (f.TimeConstraint == TimeConstraint.Fast) { score -= 0.30; reasons.Add("slowest mode"); }
        else if (f.TimeConstraint == TimeConstraint.None) { score += 0.05; reasons.Add("time-flexible"); }

        return new RenderModeScore(RenderMode.BlenderAutoDirected, Clamp01(score), JoinReasons(reasons));
    }

    private static double Clamp01(double v) => Math.Clamp(v, 0.0, 1.0);
    private static string JoinReasons(IEnumerable<string> reasons) => string.Join("; ", reasons);
}

/// <summary>Caller-supplied scene characteristics fed into the selector.</summary>
public sealed record SceneFeatures(
    int CharacterCount,
    bool HasMotion,
    SceneRealismLevel RealismLevel,
    SceneStyleHint StyleHint,
    BudgetPriority BudgetPriority,
    TimeConstraint TimeConstraint)
{
    public int CharacterCount { get; init; } = CharacterCount >= 0
        ? CharacterCount
        : throw new ArgumentOutOfRangeException(nameof(CharacterCount), "Must be non-negative.");
}

public enum SceneRealismLevel { Low = 0, Medium = 1, High = 2 }
public enum SceneStyleHint { Cinematic = 0, Educational = 1, News = 2, Mythological = 3 }
public enum BudgetPriority { Cost = 0, Balanced = 1, Quality = 2 }
public enum TimeConstraint { Fast = 0, Normal = 1, None = 2 }

public sealed record RenderModeScore(RenderMode Mode, double Score, string Reasoning);

public sealed record RenderModeRecommendation(
    RenderMode RecommendedMode,
    double Confidence,
    IReadOnlyList<RenderModeScore> RankedScores,
    RenderModeSelectorPolicy AppliedPolicy);

public sealed record RenderModeSelectorPolicy(
    double SlideshowBaseline = 0.30,
    double Parallax2_5DBaseline = 0.40,
    double BlenderParametricBaseline = 0.25,
    double BlenderAutoDirectedBaseline = 0.20)
{
    public static RenderModeSelectorPolicy Default { get; } = new();

    public double SlideshowBaseline { get; init; } = ValidateRange(SlideshowBaseline, nameof(SlideshowBaseline));
    public double Parallax2_5DBaseline { get; init; } = ValidateRange(Parallax2_5DBaseline, nameof(Parallax2_5DBaseline));
    public double BlenderParametricBaseline { get; init; } = ValidateRange(BlenderParametricBaseline, nameof(BlenderParametricBaseline));
    public double BlenderAutoDirectedBaseline { get; init; } = ValidateRange(BlenderAutoDirectedBaseline, nameof(BlenderAutoDirectedBaseline));

    private static double ValidateRange(double v, string name) =>
        v is >= 0 and <= 1 ? v : throw new ArgumentOutOfRangeException(name, "Must be in [0, 1].");
}
