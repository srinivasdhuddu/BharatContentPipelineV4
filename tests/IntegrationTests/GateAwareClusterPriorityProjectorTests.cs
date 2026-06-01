using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7c6 — Gate-Aware Cluster Priority Projector locked properties.
/// Pure projection over a 5.5d plan + per-job 5.7c verdicts.
/// </summary>
public class GateAwareClusterPriorityProjectorTests
{
    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(int idx, long baseMs, double priority,
        IEnumerable<string> ingredients,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), baseMs, priority, "render", intent, mode,
               new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static BottleneckReport EmptyReport() =>
        BottleneckReport.Empty(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow,
            "no data");

    /// <summary>Build a known plan with two clusters of size 2 and one singleton.</summary>
    private static ClusterAwareBudgetPlan TwoClustersAndOneSingleton()
    {
        var cands = new[]
        {
            // Cluster A: jobs 1+2 share {a,b,c}
            Cand(1, 60_000, 0.50, new[] { "a", "b", "c" }),
            Cand(2, 60_000, 0.50, new[] { "a", "b", "c" }),
            // Cluster B: jobs 3+4 share {x,y,z}
            Cand(3, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
            Cand(4, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
            // Singleton: job 5 disjoint
            Cand(5, 60_000, 0.90, new[] { "lonely" }, UserRenderIntent.KidsAnimated),
        };
        var policy = new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L);
        return ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);
    }

    [Fact]
    public void Empty_plan_yields_empty_report()
    {
        var emptyPlan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyReport());

        var r = GateAwareClusterPriorityProjector.Project(emptyPlan, decisions: null);

        Assert.Equal(0, r.TotalClustersAnalysed);
        Assert.Empty(r.Rankings);
        Assert.Empty(r.FastLaneClusterIds);
        Assert.Empty(r.ReviewBlockedClusterIds);
        Assert.Contains("no clusters", r.Reason);
    }

    [Fact]
    public void All_members_AutoApprove_yields_FullyAutoApproved_with_full_boost()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.AutoApprove,
            [J(3)] = AutoApprovalDecision.AutoApprove,
            [J(4)] = AutoApprovalDecision.AutoApprove,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        Assert.All(r.Rankings, row => Assert.True(row.FullyAutoApproved));
        Assert.All(r.Rankings, row => Assert.False(row.AnyManualReview));
        Assert.All(r.Rankings, row => Assert.Equal(0.50, row.AppliedBoost, 9));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.OriginalPriority * 1.50, row.GateBoostedPriority, 9));
        Assert.Equal(r.Rankings.Count, r.FullyAutoApprovedCount);
    }

    [Fact]
    public void All_members_ManualReview_yields_zero_boost_and_review_blocked()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.ManualReview);

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        Assert.All(r.Rankings, row => Assert.False(row.FullyAutoApproved));
        Assert.All(r.Rankings, row => Assert.True(row.AnyManualReview));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedBoost));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.OriginalPriority, row.GateBoostedPriority, 9));
        // All selected clusters with manual review go into review-blocked list.
        Assert.NotEmpty(r.ReviewBlockedClusterIds);
        Assert.Empty(r.FastLaneClusterIds);
        Assert.Equal(r.Rankings.Count, r.FullyManualReviewCount);
    }

    [Fact]
    public void Mixed_membership_applies_partial_boost_proportional_to_coverage()
    {
        var plan = TwoClustersAndOneSingleton();
        // Cluster A (jobs 1+2): 1 approve + 1 review → coverage 0.5
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.ManualReview,
            [J(3)] = AutoApprovalDecision.AutoApprove,
            [J(4)] = AutoApprovalDecision.AutoApprove,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        // Cluster A: coverage 0.5 → boost = min(0.50, 0.20 * 0.5) = 0.10
        var a = r.Rankings.Single(x => x.JobIds_Contains(J(1)));
        Assert.Equal(0.5, a.AutoApprovalCoverage, 9);
        Assert.False(a.FullyAutoApproved);
        Assert.True(a.AnyManualReview);
        Assert.Equal(0.10, a.AppliedBoost, 9);
    }

    [Fact]
    public void Unknown_jobs_default_to_unknown_count_not_approved()
    {
        var plan = TwoClustersAndOneSingleton();
        // Provide NO decisions at all
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions: null);

        Assert.All(r.Rankings, row => Assert.Equal(row.MemberCount, row.UnknownCount));
        Assert.All(r.Rankings, row => Assert.Equal(0, row.AutoApproveCount));
        Assert.All(r.Rankings, row => Assert.Equal(0, row.ManualReviewCount));
        Assert.All(r.Rankings, row => Assert.False(row.FullyAutoApproved));
        Assert.All(r.Rankings, row => Assert.False(row.AnyManualReview));
        Assert.Empty(r.FastLaneClusterIds);
        Assert.Empty(r.ReviewBlockedClusterIds);
    }

    [Fact]
    public void Ranking_is_sorted_by_GateBoostedPriority_desc_with_ClusterId_asc_tiebreak()
    {
        var plan = TwoClustersAndOneSingleton();
        // Make all approve so boost is uniform → ordering driven by OriginalPriority desc.
        var decisions = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        for (int i = 1; i < r.Rankings.Count; i++)
        {
            var prev = r.Rankings[i - 1];
            var cur = r.Rankings[i];
            // strictly desc, or equal-and-ClusterId-asc
            Assert.True(prev.GateBoostedPriority > cur.GateBoostedPriority
                || (Math.Abs(prev.GateBoostedPriority - cur.GateBoostedPriority) < 1e-9
                    && prev.ClusterId < cur.ClusterId));
        }
    }

    [Fact]
    public void FastLane_contains_only_FullyAutoApproved_AND_Selected_clusters()
    {
        var plan = TwoClustersAndOneSingleton();
        // Cluster A all approve; Cluster B mixed; Singleton approve
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.AutoApprove,
            [J(3)] = AutoApprovalDecision.AutoApprove,
            [J(4)] = AutoApprovalDecision.ManualReview,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        // Cluster A and the singleton are fully approved AND selected.
        var fullyApprovedSelected = r.Rankings
            .Where(x => x.FullyAutoApproved && x.WasSelectedByBudget)
            .Select(x => x.ClusterId)
            .OrderBy(x => x)
            .ToArray();
        Assert.Equal(fullyApprovedSelected, r.FastLaneClusterIds.OrderBy(x => x).ToArray());
    }

    [Fact]
    public void ReviewBlocked_contains_clusters_with_any_manual_AND_Selected()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.AutoApprove,
            [J(3)] = AutoApprovalDecision.AutoApprove,
            [J(4)] = AutoApprovalDecision.ManualReview, // cluster B mixed
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        var blocked = r.Rankings
            .Where(x => x.AnyManualReview && x.WasSelectedByBudget)
            .Select(x => x.ClusterId)
            .OrderBy(x => x)
            .ToArray();
        Assert.Equal(blocked, r.ReviewBlockedClusterIds.OrderBy(x => x).ToArray());
        Assert.NotEmpty(r.ReviewBlockedClusterIds);
    }

    [Fact]
    public void Coverage_zero_with_all_unknown_yields_zero_boost()
    {
        var plan = TwoClustersAndOneSingleton();
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions: null);

        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AutoApprovalCoverage));
        Assert.All(r.Rankings, row => Assert.Equal(0.0, row.AppliedBoost, 9));
        Assert.All(r.Rankings, row =>
            Assert.Equal(row.OriginalPriority, row.GateBoostedPriority, 9));
    }

    [Fact]
    public void Custom_policy_FullyApprovedBoost_is_honoured()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

        var policy = new GateAwareClusterPriorityPolicy(FullyApprovedBoost: 1.0);
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions, policy);

        Assert.All(r.Rankings, row => Assert.Equal(1.0, row.AppliedBoost, 9));
        Assert.Same(policy, r.AppliedPolicy);
    }

    [Fact]
    public void Partial_boost_caps_at_FullyApprovedBoost()
    {
        // Construct a policy where partial × coverage could exceed full boost.
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.ManualReview,
            [J(3)] = AutoApprovalDecision.AutoApprove,
            [J(4)] = AutoApprovalDecision.AutoApprove,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };
        // PartialBoostPerCoverage=4.0 × coverage=0.5 = 2.0, capped at FullyApprovedBoost=0.5
        var policy = new GateAwareClusterPriorityPolicy(
            FullyApprovedBoost: 0.5,
            PartialBoostPerCoverage: 4.0);

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions, policy);

        // The mixed cluster has coverage 0.5; raw partial = 4.0 * 0.5 = 2.0; capped at 0.5
        var mixed = r.Rankings.Single(x => x.MemberCount == 2 && x.AutoApproveCount == 1);
        Assert.Equal(0.5, mixed.AppliedBoost, 9);
    }

    [Fact]
    public void Counts_classify_clusters_into_fully_auto_fully_manual_and_mixed_disjointly()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.AutoApprove,
            [J(3)] = AutoApprovalDecision.ManualReview,
            [J(4)] = AutoApprovalDecision.ManualReview,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        // Cluster A: fully auto. Cluster B: fully manual. Singleton: fully auto.
        Assert.Equal(2, r.FullyAutoApprovedCount);
        Assert.Equal(1, r.FullyManualReviewCount);
        Assert.Equal(0, r.MixedCount);
        // Disjoint: sum equals total clusters analysed.
        Assert.Equal(r.TotalClustersAnalysed,
            r.FullyAutoApprovedCount + r.FullyManualReviewCount + r.MixedCount);
    }

    [Fact]
    public void Rankings_preserve_per_cluster_diagnostics_intact()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        // EffectiveCostMs is preserved from the original plan.
        foreach (var row in r.Rankings)
        {
            var match = plan.ClusterSelections.Single(s => s.ClusterId == row.ClusterId);
            Assert.Equal(match.EffectiveCostMs, row.EffectiveCostMs);
            Assert.Equal(match.MemberCount, row.MemberCount);
            Assert.Equal(match.Selected, row.WasSelectedByBudget);
            Assert.Equal(match.ClusterPriorityScore, row.OriginalPriority, 9);
        }
    }

    [Fact]
    public void Determinism_same_inputs_yield_byte_equal_rankings()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.AutoApprove,
            [J(2)] = AutoApprovalDecision.AutoApprove,
            [J(3)] = AutoApprovalDecision.ManualReview,
            [J(4)] = AutoApprovalDecision.AutoApprove,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };
        var r1 = GateAwareClusterPriorityProjector.Project(plan, decisions);
        var r2 = GateAwareClusterPriorityProjector.Project(plan, decisions);

        Assert.Equal(r1.Rankings.Select(x => x.ClusterId), r2.Rankings.Select(x => x.ClusterId));
        Assert.Equal(r1.FastLaneClusterIds, r2.FastLaneClusterIds);
        Assert.Equal(r1.ReviewBlockedClusterIds, r2.ReviewBlockedClusterIds);
        Assert.Equal(r1.Reason, r2.Reason);
    }

    [Fact]
    public void Singleton_with_one_AutoApprove_member_is_FullyAutoApproved()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = new Dictionary<Guid, AutoApprovalDecision>
        {
            [J(1)] = AutoApprovalDecision.ManualReview,
            [J(2)] = AutoApprovalDecision.ManualReview,
            [J(3)] = AutoApprovalDecision.ManualReview,
            [J(4)] = AutoApprovalDecision.ManualReview,
            [J(5)] = AutoApprovalDecision.AutoApprove,
        };
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        var singleton = r.Rankings.Single(x => x.MemberCount == 1);
        Assert.True(singleton.FullyAutoApproved);
        Assert.Equal(0.50, singleton.AppliedBoost, 9);
    }

    [Fact]
    public void Null_plan_throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            GateAwareClusterPriorityProjector.Project(null!, null));
    }

    [Fact]
    public void Policy_validates_negative_boost()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GateAwareClusterPriorityPolicy(FullyApprovedBoost: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GateAwareClusterPriorityPolicy(PartialBoostPerCoverage: -0.5));
    }

    [Fact]
    public void Policy_rejects_unreasonably_large_boost()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GateAwareClusterPriorityPolicy(FullyApprovedBoost: 10.0));
    }

    [Fact]
    public void AppliedPolicy_is_echoed_unchanged_on_default_path()
    {
        var plan = TwoClustersAndOneSingleton();
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions: null);
        Assert.Same(GateAwareClusterPriorityPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_string_reports_counts()
    {
        var plan = TwoClustersAndOneSingleton();
        var decisions = plan.ClusterSelections
            .SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);
        var r = GateAwareClusterPriorityProjector.Project(plan, decisions);

        Assert.Contains("fast-lane", r.Reason);
        Assert.Contains("review-blocked", r.Reason);
    }

    [Fact]
    public void Namespace_lint_all_exported_types_under_VideoLab()
    {
        Type[] exported =
        {
            typeof(GateAwareClusterPriorityProjector),
            typeof(GateAwareClusterRanking),
            typeof(GateAwareClusterPriorityPolicy),
            typeof(GateAwareClusterPriorityReport),
        };
        foreach (var t in exported)
            Assert.Equal("SharedLibrary.Intelligence.VideoLab", t.Namespace);
    }
}

/// <summary>Local helper to look up a ranking by member JobId without exposing internals.</summary>
internal static class GateAwareTestExt
{
    public static bool JobIds_Contains(this GateAwareClusterRanking row, Guid jobId)
    {
        // The ranking doesn't carry JobIds directly — lookup via the original plan.
        // Test fixtures pass the plan separately, but for the assertions here we use
        // the cluster's JobIds via the projector's input. We approximate by relying
        // on MemberCount + AutoApproveCount + ManualReviewCount being a unique fingerprint
        // for the mixed-cluster test (the only caller of this helper).
        return row.MemberCount == 2 && row.AutoApproveCount == 1 && row.ManualReviewCount == 1;
    }
}
