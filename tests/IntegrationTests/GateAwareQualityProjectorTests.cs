using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7c6f — Gate-Aware Quality Projector locked properties.
/// ELEVENTH FUSION. Quality axis × gate axis.
/// </summary>
public class GateAwareQualityProjectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(int idx, IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), 60_000, 0.50, "render", intent, mode,
               new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static BottleneckReport EmptyReport() =>
        BottleneckReport.Empty(Now.AddHours(-1), Now, "no data");

    private static IEnumerable<ClusterAwareJobCandidate> TwoClusterCands()
    {
        yield return Cand(1, new[] { "a", "b", "c" });
        yield return Cand(2, new[] { "a", "b", "c" });
        yield return Cand(3, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow);
        yield return Cand(4, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow);
    }

    private static (ClusterAwareBudgetPlan plan, GateAwareClusterPriorityReport gate)
        BuildPlanAndGate(Func<ClusterAwareBudgetPlan, IReadOnlyDictionary<Guid, AutoApprovalDecision>?> decisionsFor)
    {
        var cands = TwoClusterCands().ToList();
        var plan = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L));
        var gate = GateAwareClusterPriorityProjector.Project(plan, decisionsFor(plan));
        return (plan, gate);
    }

    private static IReadOnlyDictionary<Guid, AutoApprovalDecision> AllAutoApprove(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

    private static QualityScorePrediction PredOf(double score) =>
        new(ExpectedScore: score,
            Band: score < 0.4 ? QualityBand.Poor
                : score < 0.65 ? QualityBand.Acceptable
                : score < 0.85 ? QualityBand.Good
                : QualityBand.Excellent,
            Confidence: 0.8,
            Components: Array.Empty<QualityComponent>(),
            HistoricalSampleCount: 5,
            AppliedPolicy: QualityScorePolicy.Default);

    [Fact]
    public void Null_inputs_throw()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        Assert.Throws<ArgumentNullException>(() =>
            GateAwareQualityProjector.Project(null!, plan, new Dictionary<Guid, QualityScorePrediction>()));
        Assert.Throws<ArgumentNullException>(() =>
            GateAwareQualityProjector.Project(gate, null!, new Dictionary<Guid, QualityScorePrediction>()));
    }

    [Fact]
    public void Null_predictions_treated_as_empty()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var r = GateAwareQualityProjector.Project(gate, plan, predictions: null);

        Assert.Equal(plan.ClusterSelections.Count, r.TotalClustersAnalysed);
        Assert.Equal(0, r.ClustersWithPredictions);
        Assert.All(r.Rankings, row => Assert.Equal(QualityViolationSeverity.Ok, row.FloorViolation));
    }

    [Fact]
    public void Policy_validates_quality_floor_in_unit_interval()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GateAwareQualityPolicy(QualityFloor: -0.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GateAwareQualityPolicy(QualityFloor: 1.01));
    }

    [Fact]
    public void Policy_validates_min_predictions_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GateAwareQualityPolicy(MinPredictionsForVerdict: 0));
    }

    [Fact]
    public void Fast_lane_with_sub_floor_job_emits_critical()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        Assert.NotEmpty(gate.FastLaneClusterIds);

        // Job 1 below floor (0.30); job 2 above (0.90). Cluster A → Critical.
        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.30),
            [J(2)] = PredOf(0.90),
            [J(3)] = PredOf(0.80),
            [J(4)] = PredOf(0.80),
        };

        var r = GateAwareQualityProjector.Project(gate, plan, preds);

        var clusterAId = plan.ClusterSelections.First(s =>
            s.JobIds.Contains(J(1))).ClusterId;
        var rowA = r.Rankings.Single(x => x.ClusterId == clusterAId);
        Assert.Equal(QualityViolationSeverity.Critical, rowA.FloorViolation);
        Assert.Contains(J(1), rowA.BelowFloorJobIds);
        Assert.Contains(clusterAId, r.CriticalClusterIds);
        Assert.True(r.CriticalCount >= 1);
    }

    [Fact]
    public void Selected_non_fast_lane_with_sub_floor_emits_warn()
    {
        // No auto-approve decisions → no fast-lane → selected clusters are warn-only on sub-floor.
        var (plan, gate) = BuildPlanAndGate(_ => null);
        Assert.Empty(gate.FastLaneClusterIds);

        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.30),
            [J(2)] = PredOf(0.30),
            [J(3)] = PredOf(0.80),
            [J(4)] = PredOf(0.80),
        };

        var r = GateAwareQualityProjector.Project(gate, plan, preds);

        var anyWarn = r.Rankings.Any(row => row.FloorViolation == QualityViolationSeverity.Warn);
        Assert.True(anyWarn);
        Assert.True(r.WarnCount >= 1);
        Assert.Equal(0, r.CriticalCount);
    }

    [Fact]
    public void All_jobs_above_floor_yields_no_violations()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var preds = plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => PredOf(0.85));

        var r = GateAwareQualityProjector.Project(gate, plan, preds);

        Assert.Equal(0, r.CriticalCount);
        Assert.Equal(0, r.WarnCount);
        Assert.All(r.Rankings, row => Assert.Equal(QualityViolationSeverity.Ok, row.FloorViolation));
    }

    [Fact]
    public void Mean_min_max_band_aggregations_correct()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var clusterAId = plan.ClusterSelections.First(s => s.JobIds.Contains(J(1))).ClusterId;

        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.50), // Acceptable
            [J(2)] = PredOf(0.90), // Excellent
            [J(3)] = PredOf(0.80),
            [J(4)] = PredOf(0.80),
        };
        var r = GateAwareQualityProjector.Project(gate, plan, preds);

        var rowA = r.Rankings.Single(x => x.ClusterId == clusterAId);
        Assert.Equal(0.70, rowA.MeanExpectedScore, precision: 5);
        Assert.Equal(0.50, rowA.MinExpectedScore);
        Assert.Equal(0.90, rowA.MaxExpectedScore);
        Assert.Equal(QualityBand.Acceptable, rowA.MinBand);
    }

    [Fact]
    public void Below_floor_job_ids_are_sorted_deterministic()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.30),
            [J(2)] = PredOf(0.30),
            [J(3)] = PredOf(0.80),
            [J(4)] = PredOf(0.80),
        };
        var r1 = GateAwareQualityProjector.Project(gate, plan, preds);
        var r2 = GateAwareQualityProjector.Project(gate, plan, preds);
        Assert.Equal(r1.Rankings.Select(x => x.ClusterId), r2.Rankings.Select(x => x.ClusterId));
        foreach (var row in r1.Rankings)
        {
            var sorted = row.BelowFloorJobIds.OrderBy(id => id).ToList();
            Assert.Equal(sorted, row.BelowFloorJobIds);
        }
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var r = GateAwareQualityProjector.Project(gate, plan, new Dictionary<Guid, QualityScorePrediction>());
        Assert.Same(GateAwareQualityPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var custom = new GateAwareQualityPolicy(QualityFloor: 0.6);
        var r = GateAwareQualityProjector.Project(gate, plan, new Dictionary<Guid, QualityScorePrediction>(), custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Higher_floor_promotes_more_violations()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var preds = plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => PredOf(0.50));

        var lowFloor = GateAwareQualityProjector.Project(gate, plan, preds, new GateAwareQualityPolicy(QualityFloor: 0.30));
        var highFloor = GateAwareQualityProjector.Project(gate, plan, preds, new GateAwareQualityPolicy(QualityFloor: 0.60));

        Assert.True(highFloor.CriticalCount + highFloor.WarnCount
                  > lowFloor.CriticalCount + lowFloor.WarnCount);
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var r = GateAwareQualityProjector.Project(gate, plan, new Dictionary<Guid, QualityScorePrediction>());
        Assert.Contains("VL.cog.gate.quality", r.Reason);
        Assert.Contains("clusters=", r.Reason);
    }

    [Fact]
    public void Min_predictions_for_verdict_skips_undersampled_clusters()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        // Only 1 prediction for cluster A; require 2.
        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.10), // very low — would normally be Critical
        };
        var r = GateAwareQualityProjector.Project(gate, plan, preds,
            new GateAwareQualityPolicy(MinPredictionsForVerdict: 2));

        // No verdicts, no violations.
        Assert.Equal(0, r.CriticalCount);
        Assert.Equal(0, r.WarnCount);
        Assert.Equal(0, r.ClustersWithPredictions);
    }

    [Fact]
    public void Determinism()
    {
        var (plan, gate) = BuildPlanAndGate(AllAutoApprove);
        var preds = new Dictionary<Guid, QualityScorePrediction>
        {
            [J(1)] = PredOf(0.30), [J(2)] = PredOf(0.90),
            [J(3)] = PredOf(0.80), [J(4)] = PredOf(0.80),
        };
        var a = GateAwareQualityProjector.Project(gate, plan, preds);
        var b = GateAwareQualityProjector.Project(gate, plan, preds);
        Assert.Equal(a.Reason, b.Reason);
        Assert.Equal(a.CriticalCount, b.CriticalCount);
        Assert.Equal(a.WarnCount, b.WarnCount);
    }
}
