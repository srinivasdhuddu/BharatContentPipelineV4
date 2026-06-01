using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8e — Lab Health Scorecard locked properties.
/// FIFTEENTH FUSION. Aggregates 5.8 + 5.8d + 5.7c6f into a single 0..100 grade.
/// </summary>
public class LabHealthScorecardTests
{
    private static CoherenceReport CleanCoherence() =>
        new(
            Findings: new List<CoherenceFinding>(),
            OverallSeverity: CoherenceSeverity.Ok,
            OkCount: 5, WarnCount: 0, CriticalCount: 0,
            Reason: "all green",
            AppliedPolicy: CoherencePolicy.Default);

    private static CoherenceReport WarningCoherence(int warnCount) =>
        new(
            Findings: Enumerable.Range(0, warnCount).Select(i =>
                new CoherenceFinding("hot-lane-cache-coverage", CoherenceSeverity.Warn, $"warn{i}",
                    Array.Empty<string>(), "5.7c6e")).ToList<CoherenceFinding>(),
            OverallSeverity: CoherenceSeverity.Warn,
            OkCount: 4, WarnCount: warnCount, CriticalCount: 0,
            Reason: "warn",
            AppliedPolicy: CoherencePolicy.Default);

    private static CoherenceReport CriticalCoherence(int criticalCount) =>
        new(
            Findings: Enumerable.Range(0, criticalCount).Select(i =>
                new CoherenceFinding("fast-lane-implies-selected", CoherenceSeverity.Critical, $"crit{i}",
                    Array.Empty<string>(), "5.5d")).ToList<CoherenceFinding>(),
            OverallSeverity: CoherenceSeverity.Critical,
            OkCount: 3, WarnCount: 0, CriticalCount: criticalCount,
            Reason: "crit",
            AppliedPolicy: CoherencePolicy.Default);

    [Fact]
    public void Null_coherence_throws()
        => Assert.Throws<ArgumentNullException>(() => LabHealthScorecard.Score(null!));

    [Fact]
    public void Policy_validates_penalties_non_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabHealthPolicy(CriticalFindingPenalty: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabHealthPolicy(WarnFindingPenalty: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabHealthPolicy(FragilityInversionPenalty: -1));
    }

    [Fact]
    public void Clean_inputs_score_perfect_grade_A()
    {
        var r = LabHealthScorecard.Score(CleanCoherence());
        Assert.Equal(100, r.OverallScore);
        Assert.Equal(LabHealthGrade.A, r.OverallGrade);
        Assert.Equal(0, r.TotalCriticalCount);
        Assert.Equal(0, r.TotalWarnCount);
        Assert.Equal(0, r.TotalInversionCount);
    }

    [Fact]
    public void Critical_findings_drop_score()
    {
        var clean = LabHealthScorecard.Score(CleanCoherence());
        var dirty = LabHealthScorecard.Score(CriticalCoherence(2));
        Assert.True(dirty.OverallScore < clean.OverallScore);
        Assert.True(dirty.TotalCriticalCount == 2);
    }

    [Fact]
    public void Critical_grade_F_when_enough_criticals()
    {
        // 4 criticals × 25 penalty = 100; coherence score → 0.
        // No quality, no stress → fragility = 100. Average = 50 → F.
        var r = LabHealthScorecard.Score(CriticalCoherence(4));
        Assert.True(r.OverallScore <= 60);
    }

    [Fact]
    public void Score_clamps_to_zero_when_penalties_overflow()
    {
        var r = LabHealthScorecard.Score(CriticalCoherence(100));
        var coherenceAxis = r.AxisScores.First(a => a.AxisName == "coherence");
        Assert.Equal(0, coherenceAxis.Score);
        Assert.Equal(LabHealthGrade.F, coherenceAxis.Grade);
    }

    [Fact]
    public void Stress_inversions_drop_fragility_axis()
    {
        var stress = new StressTestReport(
            Knob: StressKnob.BudgetMs,
            Metric: StressMetric.SelectedJobCount,
            IsMonotonic: false, IsStrictlyMonotonic: false,
            IsNonDecreasing: false, IsNonIncreasing: false,
            InversionCount: 3, MaxStepDelta: 5,
            Steps: Array.Empty<StressStep>(),
            Reason: "synthetic", AppliedPolicy: StressTestPolicy.Default);

        var r = LabHealthScorecard.Score(CleanCoherence(), new[] { stress });

        var fragility = r.AxisScores.First(a => a.AxisName == "fragility");
        Assert.Equal(70, fragility.Score); // 100 - 3*10
        Assert.Equal(3, r.TotalInversionCount);
    }

    [Fact]
    public void Quality_axis_only_present_when_quality_report_supplied()
    {
        var withoutQuality = LabHealthScorecard.Score(CleanCoherence());
        Assert.DoesNotContain(withoutQuality.AxisScores, a => a.AxisName == "quality");

        var qualityReport = new GateAwareQualityReport(
            Rankings: Array.Empty<ClusterQualityRanking>(),
            CriticalClusterIds: Array.Empty<int>(),
            WarnClusterIds: Array.Empty<int>(),
            TotalClustersAnalysed: 0, ClustersWithPredictions: 0,
            CriticalCount: 0, WarnCount: 0,
            Reason: "empty", AppliedPolicy: GateAwareQualityPolicy.Default);

        var withQuality = LabHealthScorecard.Score(CleanCoherence(), null, qualityReport);
        Assert.Contains(withQuality.AxisScores, a => a.AxisName == "quality");
    }

    [Fact]
    public void Grade_thresholds_correct()
    {
        Assert.Equal(LabHealthGrade.A, GradeFor(0));   // empty axes → 100
        Assert.Equal(LabHealthGrade.A, GradeFor(0));
        // Specific thresholds test via warn count.
        // 1 warn × 5 = 95 → coherence axis 95 → fragility 100 → avg 97 → A
        Assert.Equal(LabHealthGrade.A, LabHealthScorecard.Score(WarningCoherence(1)).OverallGrade);
        // 5 warns × 5 = 75 → coherence 75 → fragility 100 → avg 88 → B
        Assert.Equal(LabHealthGrade.B, LabHealthScorecard.Score(WarningCoherence(5)).OverallGrade);
    }

    private static LabHealthGrade GradeFor(int warnCount)
        => LabHealthScorecard.Score(WarningCoherence(warnCount)).OverallGrade;

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = LabHealthScorecard.Score(CleanCoherence());
        Assert.Same(LabHealthPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var custom = new LabHealthPolicy(CriticalFindingPenalty: 50);
        var r = LabHealthScorecard.Score(CleanCoherence(), null, null, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = LabHealthScorecard.Score(CleanCoherence());
        Assert.Contains("VL.cog.health", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var a = LabHealthScorecard.Score(CriticalCoherence(2));
        var b = LabHealthScorecard.Score(CriticalCoherence(2));
        Assert.Equal(a.OverallScore, b.OverallScore);
        Assert.Equal(a.OverallGrade, b.OverallGrade);
    }

    [Fact]
    public void Penalties_are_additive_warn_then_critical()
    {
        var combined = new CoherenceReport(
            Findings: new List<CoherenceFinding>
            {
                new("a", CoherenceSeverity.Critical, "c", Array.Empty<string>(), "p"),
                new("b", CoherenceSeverity.Warn,     "w", Array.Empty<string>(), "p"),
            },
            OverallSeverity: CoherenceSeverity.Critical,
            OkCount: 0, WarnCount: 1, CriticalCount: 1,
            Reason: "mix", AppliedPolicy: CoherencePolicy.Default);

        var r = LabHealthScorecard.Score(combined);
        var coherence = r.AxisScores.First(a => a.AxisName == "coherence");
        Assert.Equal(70, coherence.Score); // 100 - 25 - 5
    }
}
