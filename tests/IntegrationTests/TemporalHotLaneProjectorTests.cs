using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7c6d — Temporal Hot-Lane Projector locked properties.
/// EIGHTH FUSION: 5.7c6 (gate-aware cluster priority) × per-job publish deadlines.
/// </summary>
public class TemporalHotLaneProjectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(int idx, long baseMs, double priority,
        IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), baseMs, priority, "render", intent, mode,
               new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static BottleneckReport EmptyReport() =>
        BottleneckReport.Empty(Now.AddHours(-1), Now, "no data");

    private static ClusterAwareBudgetPlan TwoClustersAndOneSingleton()
    {
        var cands = new[]
        {
            Cand(1, 60_000, 0.50, new[] { "a", "b", "c" }),
            Cand(2, 60_000, 0.50, new[] { "a", "b", "c" }),
            Cand(3, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
            Cand(4, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
            Cand(5, 60_000, 0.90, new[] { "lonely" }, UserRenderIntent.KidsAnimated),
        };
        return ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L));
    }

    private static GateAwareClusterPriorityReport AllAutoApproved(ClusterAwareBudgetPlan plan)
    {
        var dec = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);
        return GateAwareClusterPriorityProjector.Project(plan, dec);
    }

    private static GateAwareClusterPriorityReport AllManualReview(ClusterAwareBudgetPlan plan)
    {
        var dec = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.ManualReview);
        return GateAwareClusterPriorityProjector.Project(plan, dec);
    }

    [Fact]
    public void Null_gate_report_throws()
    {
        var plan = TwoClustersAndOneSingleton();
        Assert.Throws<ArgumentNullException>(() =>
            TemporalHotLaneProjector.Project(null!, plan, deadlines: null, Now));
    }

    [Fact]
    public void Null_plan_throws()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        Assert.Throws<ArgumentNullException>(() =>
            TemporalHotLaneProjector.Project(gate, null!, deadlines: null, Now));
    }

    [Fact]
    public void Empty_gate_report_yields_empty_rankings()
    {
        var emptyPlan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyReport());
        var emptyGate = GateAwareClusterPriorityProjector.Project(emptyPlan, decisions: null);

        var r = TemporalHotLaneProjector.Project(emptyGate, emptyPlan, deadlines: null, Now);

        Assert.Equal(0, r.TotalClustersAnalysed);
        Assert.Empty(r.Rankings);
        Assert.Empty(r.HotLaneClusterIds);
        Assert.Equal(0, r.EligibleForBoostCount);
        Assert.Equal(0, r.BoostedCount);
        Assert.Contains("empty gate report", r.Reason);
    }

    [Fact]
    public void Null_deadlines_yields_zero_temporal_boost_everywhere()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines: null, Now);

        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedTemporalBoost));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.GateBoostedPriority, row.TemporalBoostedPriority, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0, row.MembersWithDeadline));
        Assert.All(r.Rankings, row => Assert.Null(row.EarliestDeadlineUtc));
        Assert.Empty(r.HotLaneClusterIds);
        Assert.Equal(0, r.BoostedCount);
        // every cluster is fully-auto-approved → eligible, but no deadline data → no boost
        Assert.Equal(r.Rankings.Count, r.EligibleForBoostCount);
    }

    [Fact]
    public void Empty_deadlines_dict_treated_same_as_null()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        var r = TemporalHotLaneProjector.Project(
            gate, plan, new Dictionary<Guid, DateTimeOffset>(), Now);

        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedTemporalBoost));
        Assert.Empty(r.HotLaneClusterIds);
    }

    [Fact]
    public void Manual_review_cluster_never_receives_temporal_boost_even_with_imminent_deadline()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllManualReview(plan);

        // Every job has a deadline 1 hour out (urgency ~0.958).
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(1));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.All(r.Rankings, row => Assert.False(row.FullyAutoApproved));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedTemporalBoost));
        Assert.Empty(r.HotLaneClusterIds);
        Assert.Equal(0, r.EligibleForBoostCount);
        Assert.Equal(0, r.BoostedCount);
    }

    [Fact]
    public void FullyAutoApproved_with_imminent_deadline_gets_full_urgency_boost()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        // Past-due deadline → urgency saturates at 1.0 → boost = DeadlineUrgencyBoost (default 0.30).
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.All(r.Rankings, row => Assert.Equal(1.0, row.UrgencyFraction, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.HoursToDeadline, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0.30, row.AppliedTemporalBoost, 9));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.GateBoostedPriority * 1.30, row.TemporalBoostedPriority, 9));
        Assert.Equal(r.Rankings.Count, r.BoostedCount);
        Assert.Equal(r.Rankings.Count, r.EligibleForBoostCount);
    }

    [Fact]
    public void FullyAutoApproved_at_window_edge_gets_zero_boost()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        // Default window = 24h. Deadline exactly at window edge → urgency = 0.
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(24));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.UrgencyFraction, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedTemporalBoost));
        Assert.Empty(r.HotLaneClusterIds);
        Assert.Equal(0, r.BoostedCount);
        // Eligibility is gate-only — every cluster is fully-auto-approved.
        Assert.Equal(r.Rankings.Count, r.EligibleForBoostCount);
    }

    [Fact]
    public void Deadline_beyond_window_yields_zero_urgency()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        // Default window = 24h. 100h out → fraction would be -3.17, clamped to 0.
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(100));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.UrgencyFraction, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedTemporalBoost));
        Assert.Empty(r.HotLaneClusterIds);
    }

    [Fact]
    public void Earliest_member_deadline_drives_cluster_urgency()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        // Find cluster A (has J(1) and J(2)).
        var clusterA = plan.ClusterSelections.First(s => s.JobIds.Contains(J(1)));

        // J(1) deadline 6h out, J(2) deadline 2h out → earliest = 2h.
        var deadlines = new Dictionary<Guid, DateTimeOffset>
        {
            [J(1)] = Now.AddHours(6),
            [J(2)] = Now.AddHours(2),
        };

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        var rowA = r.Rankings.First(x => x.ClusterId == clusterA.ClusterId);
        Assert.Equal(2.0, rowA.HoursToDeadline, 9);
        Assert.Equal(2, rowA.MembersWithDeadline);
        Assert.NotNull(rowA.EarliestDeadlineUtc);
        Assert.Equal(Now.AddHours(2), rowA.EarliestDeadlineUtc!.Value);
        // urgency = 1 - 2/24 = 0.9166...
        Assert.Equal(1.0 - 2.0 / 24.0, rowA.UrgencyFraction, 9);
        Assert.Equal(0.30 * (1.0 - 2.0 / 24.0), rowA.AppliedTemporalBoost, 9);
    }

    [Fact]
    public void Past_due_deadline_clamps_hours_to_zero()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var clusterA = plan.ClusterSelections.First(s => s.JobIds.Contains(J(1)));

        var deadlines = new Dictionary<Guid, DateTimeOffset>
        {
            [J(1)] = Now.AddHours(-50),  // past due by 50h
            [J(2)] = Now.AddHours(-20),
        };

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        var rowA = r.Rankings.First(x => x.ClusterId == clusterA.ClusterId);
        Assert.Equal(0.0, rowA.HoursToDeadline, 9);
        Assert.Equal(1.0, rowA.UrgencyFraction, 9);
        Assert.Equal(0.30, rowA.AppliedTemporalBoost, 9);
    }

    [Fact]
    public void Sorted_by_TemporalBoostedPriority_desc_then_ClusterId_asc()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        for (int i = 1; i < r.Rankings.Count; i++)
        {
            var prev = r.Rankings[i - 1];
            var cur = r.Rankings[i];
            Assert.True(prev.TemporalBoostedPriority >= cur.TemporalBoostedPriority);
            if (prev.TemporalBoostedPriority == cur.TemporalBoostedPriority)
                Assert.True(prev.ClusterId < cur.ClusterId);
        }
    }

    [Fact]
    public void HotLane_requires_AppliedBoost_AND_WasSelectedByBudget()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        foreach (var id in r.HotLaneClusterIds)
        {
            var row = r.Rankings.First(x => x.ClusterId == id);
            Assert.True(row.AppliedTemporalBoost > 0);
            Assert.True(row.WasSelectedByBudget);
        }

        // Inverse: rows with zero boost are NEVER in the hot-lane.
        foreach (var row in r.Rankings.Where(x => x.AppliedTemporalBoost == 0))
            Assert.DoesNotContain(row.ClusterId, r.HotLaneClusterIds);
    }

    [Fact]
    public void Partial_deadline_coverage_still_uses_earliest_present_member()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var clusterA = plan.ClusterSelections.First(s => s.JobIds.Contains(J(1)));

        // Only J(1) has a deadline; J(2) absent → still drives urgency for cluster A.
        var deadlines = new Dictionary<Guid, DateTimeOffset>
        {
            [J(1)] = Now.AddHours(3),
        };

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);
        var rowA = r.Rankings.First(x => x.ClusterId == clusterA.ClusterId);

        Assert.Equal(1, rowA.MembersWithDeadline);
        Assert.Equal(3.0, rowA.HoursToDeadline, 9);
        Assert.True(rowA.AppliedTemporalBoost > 0);
    }

    [Fact]
    public void Custom_DeadlineUrgencyBoost_is_applied_exactly()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var policy = new TemporalHotLanePolicy(DeadlineUrgencyBoost: 1.0);
        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now, policy);

        Assert.All(r.Rankings, row => Assert.Equal(1.0, row.AppliedTemporalBoost, 9));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.GateBoostedPriority * 2.0, row.TemporalBoostedPriority, 9));
    }

    [Fact]
    public void Custom_UrgencyWindow_changes_urgency_calculation()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        // Deadline 6h out. Default window=24h → urgency=0.75. With window=12h → urgency=0.5.
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(6));

        var policy = new TemporalHotLanePolicy(UrgencyWindow: TimeSpan.FromHours(12));
        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now, policy);

        Assert.All(r.Rankings, row => Assert.Equal(0.5, row.UrgencyFraction, 9));
        Assert.All(r.Rankings, row => Assert.Equal(0.30 * 0.5, row.AppliedTemporalBoost, 9));
    }

    [Fact]
    public void Policy_validates_DeadlineUrgencyBoost_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TemporalHotLanePolicy(DeadlineUrgencyBoost: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TemporalHotLanePolicy(DeadlineUrgencyBoost: 5.1));
    }

    [Fact]
    public void Policy_validates_UrgencyWindow_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TemporalHotLanePolicy(UrgencyWindow: TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TemporalHotLanePolicy(UrgencyWindow: TimeSpan.FromHours(-1)));
    }

    [Fact]
    public void AppliedPolicy_echoes_when_default()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines: null, Now);

        Assert.Same(TemporalHotLanePolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_echoes_when_custom()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var custom = new TemporalHotLanePolicy(DeadlineUrgencyBoost: 0.75);

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines: null, Now, custom);

        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Determinism_same_inputs_same_outputs()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var a = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);
        var b = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.Equal(a.Reason, b.Reason);
        Assert.Equal(a.HotLaneClusterIds, b.HotLaneClusterIds);
        Assert.Equal(a.Rankings.Count, b.Rankings.Count);
        for (int i = 0; i < a.Rankings.Count; i++)
        {
            Assert.Equal(a.Rankings[i].ClusterId, b.Rankings[i].ClusterId);
            Assert.Equal(a.Rankings[i].TemporalBoostedPriority,
                         b.Rankings[i].TemporalBoostedPriority, 9);
            Assert.Equal(a.Rankings[i].AppliedTemporalBoost,
                         b.Rankings[i].AppliedTemporalBoost, 9);
            Assert.Equal(a.Rankings[i].Reason, b.Rankings[i].Reason);
        }
    }

    [Fact]
    public void Every_source_ranking_row_surfaces_in_output()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines: null, Now);

        Assert.Equal(gate.Rankings.Count, r.Rankings.Count);
        foreach (var src in gate.Rankings)
            Assert.Contains(r.Rankings, x => x.ClusterId == src.ClusterId);
    }

    [Fact]
    public void Reason_string_carries_namespace_and_diagnostics()
    {
        var plan = TwoClustersAndOneSingleton();
        var gate = AllAutoApproved(plan);
        var deadlines = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

        var r = TemporalHotLaneProjector.Project(gate, plan, deadlines, Now);

        Assert.StartsWith("VL.cog.gate.temporal", r.Reason);
        Assert.All(r.Rankings, row => Assert.StartsWith("VL.cog.gate.temporal", row.Reason));
    }
}
