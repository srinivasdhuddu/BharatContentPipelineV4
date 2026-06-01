// Bharat Cinema OS · Stage-1 Development · E0.5.S4 — NarrativeQualityProbe.
//
// Pure-static probe for the four narrative axes declared in S1.
// Each input score is in [0,1] or NaN; NaN routes the axis to
// Skipped with detail `no-upstream-data` so the spine remains
// usable before the live lifters from P0e (hook scorer) and P0k
// (ReflectivePass) ship in S5/S6.
//
// Charter §5 reason-trace, §6 sealed records, §7 pure-static, §12
// honest scope.

using System;
using System.Collections.Immutable;
using System.Globalization;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pure-static probe that emits the four narrative-axis verdicts in
/// declaration order: hook, keptPromise, beatOnMusic, reflective.
/// </summary>
public static class NarrativeQualityProbe
{
    /// <summary>Reason-trace namespace per Charter §5.</summary>
    public const string Ns = "cinema.dev.selfcert.narrative";

    public const string HookCollapse          = "hook-collapse";
    public const string PromiseBroken         = "promise-broken";
    public const string BeatDrift             = "beat-drift";
    public const string ReflectiveIncoherent  = "reflective-incoherent";
    public const string NoUpstreamData        = "no-upstream-data";

    public static ImmutableArray<SelfCertVerdict> Analyze(
        NarrativeFrameStats stats,
        NarrativeQualityThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(thresholds);

        var b = ImmutableArray.CreateBuilder<SelfCertVerdict>(initialCapacity: 4);
        b.Add(Score(SelfCertAxis.NarrativeHook,        stats.HookScore,         thresholds.HookMinScore,        HookCollapse));
        b.Add(Score(SelfCertAxis.NarrativeKeptPromise, stats.KeptPromiseScore,  thresholds.KeptPromiseMinScore, PromiseBroken));
        b.Add(Score(SelfCertAxis.NarrativeBeatOnMusic, stats.BeatOnMusicScore,  thresholds.BeatOnMusicMinScore, BeatDrift));
        b.Add(Score(SelfCertAxis.NarrativeReflective,  stats.ReflectiveScore,   thresholds.ReflectiveMinScore,  ReflectiveIncoherent));
        return b.MoveToImmutable();
    }

    // ---------------------------------------------------------------
    // Uniform shape for all four axes: NaN -> Skipped+no-upstream;
    // else clamp to [0,1] and compare against threshold. Fail path
    // appends the axis-specific sentinel detail.
    // ---------------------------------------------------------------
    private static SelfCertVerdict Score(
        string axis, double rawScore, double threshold, string failSentinel)
    {
        if (double.IsNaN(rawScore))
        {
            var detailSkip = $"threshold={F(threshold)}|" + NoUpstreamData;
            return Make(axis, double.NaN, threshold, SelfCertAxis.VerdictSkipped, detailSkip);
        }

        var score = Math.Clamp(rawScore, 0.0, 1.0);
        var pass = score >= threshold;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = $"score={F(score)}|threshold={F(threshold)}";
        if (!pass) detail += "|" + failSentinel;
        return Make(axis, score, threshold, verdict, detail);
    }

    private static SelfCertVerdict Make(
        string axis, double score, double threshold, string verdict, string detail)
        => new(axis, score, threshold, verdict, $"{Ns}|axis={axis}|{detail}");

    private static string F(double v)
        => v.ToString("0.000000", CultureInfo.InvariantCulture);
}
