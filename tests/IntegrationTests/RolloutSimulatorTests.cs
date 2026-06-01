using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8h — Rollout Simulator locked properties.
/// EIGHTEENTH FUSION. Closes the prescribe → apply → verify loop in one call.
/// </summary>
public class RolloutSimulatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(int idx, long ms, double prio,
        IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), ms, prio, "render", intent, mode,
               new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static BottleneckReport EmptyBottleneck() =>
        BottleneckReport.Empty(Now.AddHours(-1), Now, "no data");

    private static List<ClusterAwareJobCandidate> Cands() => new()
    {
        Cand(1, 60_000, 0.50, new[] { "a", "b", "c" }),
        Cand(2, 60_000, 0.50, new[] { "a", "b", "c" }),
        Cand(3, 60_000, 0.40, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        Cand(4, 60_000, 0.40, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
        Cand(5, 90_000, 0.30, new[] { "lonely" }, UserRenderIntent.KidsAnimated),
    };

    private static PolicyMutationRecommendation Rec(string knob, double mult) =>
        new(knob, MutationDirection.Increase, mult, RecommendationUrgency.Urgent,
            "test", "axis", 1);

    [Fact]
    public void Null_inputs_throw()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var recs = Array.Empty<PolicyMutationRecommendation>();
        Assert.Throws<ArgumentNullException>(() => RolloutSimulator.Simulate(null!, bn, p, recs));
        Assert.Throws<ArgumentNullException>(() => RolloutSimulator.Simulate(Cands(), null!, p, recs));
        Assert.Throws<ArgumentNullException>(() => RolloutSimulator.Simulate(Cands(), bn, null!, recs));
        Assert.Throws<ArgumentNullException>(() => RolloutSimulator.Simulate(Cands(), bn, p, null!));
    }

    [Fact]
    public void Empty_recommendations_yields_zero_deltas()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = RolloutSimulator.Simulate(Cands(), bn, p, Array.Empty<PolicyMutationRecommendation>());

        Assert.Equal(0, r.RecommendationsApplied);
        Assert.Equal(0, r.NewlySelectedJobCount);
        Assert.Equal(0, r.NewlyRejectedJobCount);
        Assert.Equal(0, r.BudgetDeltaMs);
        Assert.Equal(0, r.TotalCostDeltaMs);
    }

    [Fact]
    public void BudgetMs_increase_yields_newly_selected_jobs()
    {
        var bn = EmptyBottleneck();
        // Tiny base so increase pulls jobs in.
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var apply = new PolicyMutationApplyPolicy(MaxBudgetMultiplier: 100.0);
        var r = RolloutSimulator.Simulate(Cands(), bn, basePolicy,
            new[] { Rec("BudgetMs", 10.0) }, apply);

        Assert.True(r.RecommendationsApplied >= 1);
        Assert.True(r.BudgetDeltaMs > 0);
        Assert.True(r.NewlySelectedJobCount > 0);
    }

    [Fact]
    public void Skipped_recommendation_counts_toward_skipped()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = RolloutSimulator.Simulate(Cands(), bn, p, new[] { Rec("PrewarmTopK", 1.20) });

        Assert.Equal(0, r.RecommendationsApplied);
        Assert.Equal(1, r.RecommendationsSkipped);
        Assert.Equal(0, r.NewlySelectedJobCount);
    }

    [Fact]
    public void ApplyReport_and_CounterFactualReport_surfaced()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var r = RolloutSimulator.Simulate(Cands(), bn, p, new[] { Rec("BudgetMs", 1.20) });

        Assert.NotNull(r.ApplyReport);
        Assert.NotNull(r.CounterFactualReport);
        Assert.Same(p, r.ApplyReport.BasePolicy);
        Assert.Equal(r.ApplyReport.MutatedPolicy.BudgetMs, p.BudgetMs * 12 / 10);
    }

    [Fact]
    public void Reason_carries_namespace_and_summary()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = RolloutSimulator.Simulate(Cands(), bn, p, Array.Empty<PolicyMutationRecommendation>());
        Assert.Contains("VL.cog.rollout", r.Reason);
        Assert.Contains("applied=0", r.Reason);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = RolloutSimulator.Simulate(Cands(), bn, p, Array.Empty<PolicyMutationRecommendation>());
        Assert.Same(RolloutPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var custom = new RolloutPolicy(IncludeBeforeAfterScore: true);
        var r = RolloutSimulator.Simulate(Cands(), bn, p, Array.Empty<PolicyMutationRecommendation>(),
            null, null, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Determinism()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);
        var recs = new[] { Rec("BudgetMs", 1.20) };
        var a = RolloutSimulator.Simulate(Cands(), bn, p, recs);
        var b = RolloutSimulator.Simulate(Cands(), bn, p, recs);
        Assert.Equal(a.NewlySelectedJobCount, b.NewlySelectedJobCount);
        Assert.Equal(a.BudgetDeltaMs, b.BudgetDeltaMs);
        Assert.Equal(a.TotalCostDeltaMs, b.TotalCostDeltaMs);
    }

    [Fact]
    public void Composes_the_full_prescribe_apply_verify_loop()
    {
        // Hand-craft a coherence report → recommendations → simulate.
        var bn = EmptyBottleneck();
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 100_000);

        var coherence = new CoherenceReport(
            Findings: new List<CoherenceFinding>
            {
                new("fast-lane-implies-selected", CoherenceSeverity.Critical, "x",
                    new[] { "id1" }, "5.5d"),
            },
            OverallSeverity: CoherenceSeverity.Critical,
            OkCount: 0, WarnCount: 0, CriticalCount: 1,
            Reason: "synthetic", AppliedPolicy: CoherencePolicy.Default);

        var recReport = PolicyMutationRecommender.Recommend(coherence);
        Assert.NotEmpty(recReport.Recommendations);
        // fast-lane-implies-selected → BudgetMs increase
        Assert.Equal("BudgetMs", recReport.Recommendations[0].Knob);

        var apply = new PolicyMutationApplyPolicy(MaxBudgetMultiplier: 100.0);
        var rollout = RolloutSimulator.Simulate(Cands(), bn, basePolicy,
            recReport.Recommendations, apply);

        Assert.True(rollout.RecommendationsApplied >= 1);
        Assert.True(rollout.BudgetDeltaMs > 0);
    }
}
