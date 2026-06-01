// ============================================================================
// LabHealthScorecard — Innovation 5.8e
// ============================================================================
// FIFTEENTH FUSION. The OBSERVABILITY axis. Every prior self-audit primitive
// surfaces structured findings; 5.8e folds those findings into a single
// quantitative score (0..100) and a letter grade (A..F) the operator sees on
// the lab dashboard.
//
// Composes:
//   CoherenceReport        (5.8 — output coherence)
//   StressTestReport[]     (5.8d — per-knob fragility, zero-or-more)
//   GateAwareQualityReport (5.7c6f — quality-floor compliance, optional)
//
// Pure aggregation: no recomputation, no clock, no I/O. Every input is
// already a finished projection.
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible.
//   §K rule #5 — ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Letter grade. Operator dashboard maps to a colour band.</summary>
public enum LabHealthGrade
{
    A = 0,   // 90..100
    B = 1,   // 80..89
    C = 2,   // 70..79
    D = 3,   // 60..69
    F = 4,   //  0..59
}

/// <summary>Per-axis sub-score. Score is in [0,100].</summary>
public sealed record LabHealthAxisScore(
    string AxisName,
    int Score,
    LabHealthGrade Grade,
    string Detail);

/// <summary>Tunable knobs for 5.8e.</summary>
public sealed record LabHealthPolicy(
    int CriticalFindingPenalty = 25,
    int WarnFindingPenalty = 5,
    int FragilityInversionPenalty = 10,
    int QualityCriticalPenalty = 25,
    int QualityWarnPenalty = 5)
{
    public static LabHealthPolicy Default { get; } = new();

    public int CriticalFindingPenalty { get; init; } = CriticalFindingPenalty >= 0
        ? CriticalFindingPenalty
        : throw new ArgumentOutOfRangeException(nameof(CriticalFindingPenalty));

    public int WarnFindingPenalty { get; init; } = WarnFindingPenalty >= 0
        ? WarnFindingPenalty
        : throw new ArgumentOutOfRangeException(nameof(WarnFindingPenalty));

    public int FragilityInversionPenalty { get; init; } = FragilityInversionPenalty >= 0
        ? FragilityInversionPenalty
        : throw new ArgumentOutOfRangeException(nameof(FragilityInversionPenalty));

    public int QualityCriticalPenalty { get; init; } = QualityCriticalPenalty >= 0
        ? QualityCriticalPenalty
        : throw new ArgumentOutOfRangeException(nameof(QualityCriticalPenalty));

    public int QualityWarnPenalty { get; init; } = QualityWarnPenalty >= 0
        ? QualityWarnPenalty
        : throw new ArgumentOutOfRangeException(nameof(QualityWarnPenalty));
}

/// <summary>Final scorecard envelope.</summary>
public sealed record LabHealthReport(
    int OverallScore,
    LabHealthGrade OverallGrade,
    IReadOnlyList<LabHealthAxisScore> AxisScores,
    int TotalCriticalCount,
    int TotalWarnCount,
    int TotalInversionCount,
    string Reason,
    LabHealthPolicy AppliedPolicy);

/// <summary>Pure aggregation. FIFTEENTH FUSION — observability axis.</summary>
public static class LabHealthScorecard
{
    private const string Ns = "VL.cog.health";

    public static LabHealthReport Score(
        CoherenceReport coherence,
        IEnumerable<StressTestReport>? stressReports = null,
        GateAwareQualityReport? qualityReport = null,
        LabHealthPolicy? policy = null)
    {
        if (coherence is null) throw new ArgumentNullException(nameof(coherence));
        policy ??= LabHealthPolicy.Default;

        var stressList = (stressReports ?? Enumerable.Empty<StressTestReport>())
            .Where(r => r is not null)
            .ToList();

        var axes = new List<LabHealthAxisScore>(capacity: 3);

        // Axis 1: coherence (5.8).
        var coherenceScore = Clamp(100
            - coherence.CriticalCount * policy.CriticalFindingPenalty
            - coherence.WarnCount     * policy.WarnFindingPenalty);
        axes.Add(new LabHealthAxisScore(
            AxisName: "coherence",
            Score:    coherenceScore,
            Grade:    GradeOf(coherenceScore),
            Detail:   $"crit={coherence.CriticalCount} warn={coherence.WarnCount} ok={coherence.OkCount}"));

        // Axis 2: fragility (5.8d). Sum of inversion counts across all reports.
        int totalInversions = stressList.Sum(r => r.InversionCount);
        int reportCount = stressList.Count;
        var fragilityScore = Clamp(100 - totalInversions * policy.FragilityInversionPenalty);
        axes.Add(new LabHealthAxisScore(
            AxisName: "fragility",
            Score:    fragilityScore,
            Grade:    GradeOf(fragilityScore),
            Detail:   $"reports={reportCount} inversions={totalInversions}"));

        // Axis 3: quality (5.7c6f) — only when supplied.
        int qualityCritical = 0, qualityWarn = 0;
        if (qualityReport is not null)
        {
            qualityCritical = qualityReport.CriticalCount;
            qualityWarn = qualityReport.WarnCount;
            var qualityScore = Clamp(100
                - qualityCritical * policy.QualityCriticalPenalty
                - qualityWarn     * policy.QualityWarnPenalty);
            axes.Add(new LabHealthAxisScore(
                AxisName: "quality",
                Score:    qualityScore,
                Grade:    GradeOf(qualityScore),
                Detail:   $"crit={qualityCritical} warn={qualityWarn}"));
        }

        // Overall = arithmetic mean of axis scores. All axes weighted equally.
        var overallScore = axes.Count == 0 ? 100 : (int)Math.Round(axes.Average(a => a.Score));
        var overallGrade = GradeOf(overallScore);

        var totalCritical = coherence.CriticalCount + qualityCritical;
        var totalWarn = coherence.WarnCount + qualityWarn;

        var reason = $"{Ns}: score={overallScore} grade={overallGrade} crit={totalCritical} warn={totalWarn} inv={totalInversions}";

        return new LabHealthReport(
            OverallScore:        overallScore,
            OverallGrade:        overallGrade,
            AxisScores:          axes,
            TotalCriticalCount:  totalCritical,
            TotalWarnCount:      totalWarn,
            TotalInversionCount: totalInversions,
            Reason:              reason,
            AppliedPolicy:       policy);
    }

    private static int Clamp(int v) => v < 0 ? 0 : v > 100 ? 100 : v;

    private static LabHealthGrade GradeOf(int score)
        => score >= 90 ? LabHealthGrade.A
         : score >= 80 ? LabHealthGrade.B
         : score >= 70 ? LabHealthGrade.C
         : score >= 60 ? LabHealthGrade.D
         : LabHealthGrade.F;
}
