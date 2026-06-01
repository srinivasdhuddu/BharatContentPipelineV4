using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8c — Counter-Factual Budget Projector locked properties.
/// THIRTEENTH FUSION. "If I bump knob X, what changes?"
/// </summary>
public class CounterFactualBudgetProjectorTests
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

    [Fact]
    public void Null_inputs_throw()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        Assert.Throws<ArgumentNullException>(() => CounterFactualBudgetProjector.Project(null!, bn, p, p));
        Assert.Throws<ArgumentNullException>(() => CounterFactualBudgetProjector.Project(Cands(), null!, p, p));
        Assert.Throws<ArgumentNullException>(() => CounterFactualBudgetProjector.Project(Cands(), bn, null!, p));
        Assert.Throws<ArgumentNullException>(() => CounterFactualBudgetProjector.Project(Cands(), bn, p, null!));
    }

    [Fact]
    public void Policy_validates_max_job_deltas_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CounterFactualPolicy(MaxJobDeltasReported: 0));
    }

    [Fact]
    public void Identical_policies_yield_zero_transitions()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p, p);

        Assert.Equal(0, r.NewlySelectedJobCount);
        Assert.Equal(0, r.NewlyRejectedJobCount);
        Assert.Equal(0, r.NewlySelectedClusterCount);
        Assert.Equal(0, r.NewlyRejectedClusterCount);
        Assert.Equal(0, r.BudgetDeltaMs);
        Assert.Equal(0, r.TotalCostDeltaMs);
        Assert.All(r.JobDeltas, d => Assert.True(d.Transition == "stayed-in" || d.Transition == "stayed-out"));
    }

    [Fact]
    public void Tiny_budget_to_huge_budget_promotes_jobs()
    {
        var bn = EmptyBottleneck();
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var bigPolicy = new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L);

        var r = CounterFactualBudgetProjector.Project(Cands(), bn, basePolicy, bigPolicy);

        Assert.True(r.NewlySelectedJobCount > 0);
        Assert.True(r.BudgetDeltaMs > 0);
        Assert.Contains(r.JobDeltas, d => d.Transition == "newly-selected");
    }

    [Fact]
    public void Huge_budget_to_tiny_budget_rejects_jobs()
    {
        var bn = EmptyBottleneck();
        var basePolicy = new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L);
        var tinyPolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1);

        var r = CounterFactualBudgetProjector.Project(Cands(), bn, basePolicy, tinyPolicy);

        Assert.True(r.NewlyRejectedJobCount > 0);
        Assert.True(r.BudgetDeltaMs < 0);
        Assert.Contains(r.JobDeltas, d => d.Transition == "newly-rejected");
    }

    [Fact]
    public void Job_deltas_sorted_by_job_id()
    {
        var bn = EmptyBottleneck();
        var p1 = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var p2 = new ClusterAwareBudgetPolicy();
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2);

        var sorted = r.JobDeltas.Select(d => d.JobId).OrderBy(id => id).ToList();
        Assert.Equal(sorted, r.JobDeltas.Select(d => d.JobId).ToList());
    }

    [Fact]
    public void Cluster_deltas_join_left_and_right()
    {
        var bn = EmptyBottleneck();
        var p1 = new ClusterAwareBudgetPolicy();
        var p2 = new ClusterAwareBudgetPolicy(JaccardThreshold: 0.99); // breaks all clustering
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2);

        // Both sides yield ClusterSelections; the union must be present.
        var clusterIds = r.ClusterDeltas.Select(d => d.ClusterId).ToHashSet();
        var union = r.BaselinePlan.ClusterSelections.Select(s => s.ClusterId)
            .Union(r.MutatedPlan.ClusterSelections.Select(s => s.ClusterId))
            .ToHashSet();
        Assert.Equal(union, clusterIds);
    }

    [Fact]
    public void Cluster_cost_delta_equals_mutated_minus_baseline()
    {
        var bn = EmptyBottleneck();
        var p1 = new ClusterAwareBudgetPolicy();
        var p2 = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2);

        foreach (var cd in r.ClusterDeltas)
            Assert.Equal(cd.MutatedEffectiveCostMs - cd.BaselineEffectiveCostMs, cd.EffectiveCostDeltaMs);
    }

    [Fact]
    public void Max_job_deltas_reported_caps_output()
    {
        var bn = EmptyBottleneck();
        var p1 = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var p2 = new ClusterAwareBudgetPolicy();
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2,
            new CounterFactualPolicy(MaxJobDeltasReported: 2));

        Assert.True(r.JobDeltas.Count <= 2);
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p, p);
        Assert.Same(CounterFactualPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var custom = new CounterFactualPolicy(MaxJobDeltasReported: 50);
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p, p, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var bn = EmptyBottleneck();
        var p = new ClusterAwareBudgetPolicy();
        var r = CounterFactualBudgetProjector.Project(Cands(), bn, p, p);
        Assert.Contains("VL.cog.counterfactual", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var bn = EmptyBottleneck();
        var p1 = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var p2 = new ClusterAwareBudgetPolicy();
        var a = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2);
        var b = CounterFactualBudgetProjector.Project(Cands(), bn, p1, p2);
        Assert.Equal(a.NewlySelectedJobCount, b.NewlySelectedJobCount);
        Assert.Equal(a.NewlyRejectedJobCount, b.NewlyRejectedJobCount);
        Assert.Equal(a.JobDeltas.Select(d => d.JobId), b.JobDeltas.Select(d => d.JobId));
    }
}
