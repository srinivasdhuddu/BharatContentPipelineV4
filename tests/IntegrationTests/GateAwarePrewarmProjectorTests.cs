using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.7c6e — Gate-Aware Prewarm Projector locked properties.
/// NINTH FUSION: 5.7c6d → 5.5d6 → 5.3 along the cache axis.
/// </summary>
public class GateAwarePrewarmProjectorTests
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

    private static IEnumerable<ClusterAwareJobCandidate> TwoClusterCands()
    {
        // Cluster A: jobs 1+2 share {a, b, c}
        yield return Cand(1, 60_000, 0.50, new[] { "a", "b", "c" });
        yield return Cand(2, 60_000, 0.50, new[] { "a", "b", "c" });
        // Cluster B: jobs 3+4 share {x, y, z}
        yield return Cand(3, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow);
        yield return Cand(4, 60_000, 0.80, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow);
        // Singleton: job 5
        yield return Cand(5, 60_000, 0.90, new[] { "lonely" }, UserRenderIntent.KidsAnimated);
    }

    /// <summary>Build full chain: plan → prewarm → gate → temporal → gate-aware prewarm.</summary>
    private static (ClusterAwareBudgetPlan plan,
                    ClusterInformedPrewarmReport prewarm,
                    GateAwareClusterPriorityReport gate,
                    TemporalHotLaneReport hotLane)
        RunChain(
            Func<ClusterAwareBudgetPlan, IReadOnlyDictionary<Guid, AutoApprovalDecision>?> decisionsFor,
            Func<ClusterAwareBudgetPlan, IReadOnlyDictionary<Guid, DateTimeOffset>?> deadlinesFor)
    {
        var cands = TwoClusterCands().ToList();
        var plan = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L));
        var prewarm = ClusterInformedPrewarmPredictor.Predict(
            plan, cands, Array.Empty<IngredientUsageEntry>(), Now);
        var gate = GateAwareClusterPriorityProjector.Project(plan, decisionsFor(plan));
        var hotLane = TemporalHotLaneProjector.Project(gate, plan, deadlinesFor(plan), Now);
        return (plan, prewarm, gate, hotLane);
    }

    private static IReadOnlyDictionary<Guid, AutoApprovalDecision> AllAutoApprove(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

    private static IReadOnlyDictionary<Guid, DateTimeOffset> ImminentDeadlines(ClusterAwareBudgetPlan plan, double hoursFromNow = -1) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(hoursFromNow));

    [Fact]
    public void Null_inputs_throw()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));

        Assert.Throws<ArgumentNullException>(() =>
            GateAwarePrewarmProjector.Project(null!, hotLane, plan));
        Assert.Throws<ArgumentNullException>(() =>
            GateAwarePrewarmProjector.Project(prewarm, null!, plan));
        Assert.Throws<ArgumentNullException>(() =>
            GateAwarePrewarmProjector.Project(prewarm, hotLane, null!));
    }

    [Fact]
    public void No_hot_lane_yields_no_rank_zero_rows_and_inner_ranks_demoted_by_one()
    {
        // Hot-lane requires AutoApprove + imminent deadline. Strip deadlines → no hot-lane.
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, _ => null);

        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.Empty(hotLane.HotLaneClusterIds);
        Assert.Equal(0, r.HotLaneCoreIngredientCount);
        Assert.All(r.Recommendations, row => Assert.False(row.InHotLaneCore));
        Assert.All(r.Recommendations, row => Assert.NotEqual(0, row.GateAwarePriorityRank));

        // Every emitted row's GateAwarePriorityRank == OriginalRank + 1.
        foreach (var row in r.Recommendations)
            Assert.Equal(row.OriginalRank + 1, row.GateAwarePriorityRank);
    }

    [Fact]
    public void Hot_lane_cluster_shared_ingredients_promoted_to_rank_zero()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));

        Assert.NotEmpty(hotLane.HotLaneClusterIds);

        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        // Cluster A shares {a,b,c}, cluster B shares {x,y,z}. Both clusters should
        // be hot-lane (all-AutoApprove + past-due deadlines on every job).
        var hotLaneIngredients = r.Recommendations
            .Where(x => x.InHotLaneCore)
            .Select(x => x.IngredientId)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("a", hotLaneIngredients);
        Assert.Contains("b", hotLaneIngredients);
        Assert.Contains("c", hotLaneIngredients);
        Assert.Contains("x", hotLaneIngredients);
        Assert.Contains("y", hotLaneIngredients);
        Assert.Contains("z", hotLaneIngredients);
        Assert.All(r.Recommendations.Where(x => x.InHotLaneCore),
            row => Assert.Equal(0, row.GateAwarePriorityRank));
    }

    [Fact]
    public void Singleton_lonely_ingredient_never_hot_lane()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        var lonely = r.Recommendations.FirstOrDefault(x => x.IngredientId == "lonely");
        Assert.NotNull(lonely);
        Assert.False(lonely!.InHotLaneCore);
        // "lonely" came from the singleton (synthetic ClusterId < 0), so even if its
        // synthetic cluster appeared in HotLaneClusterIds, the projector skips it
        // because synthetics have no SharedIngredients in the AffinityReport.
    }

    [Fact]
    public void Rank_ordering_strict_zero_then_rest_with_score_desc_then_id_asc()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        for (int i = 1; i < r.Recommendations.Count; i++)
        {
            var a = r.Recommendations[i - 1];
            var b = r.Recommendations[i];
            Assert.True(a.GateAwarePriorityRank <= b.GateAwarePriorityRank);
            if (a.GateAwarePriorityRank == b.GateAwarePriorityRank)
            {
                Assert.True(a.Score >= b.Score);
                if (a.Score == b.Score)
                    Assert.True(string.CompareOrdinal(a.IngredientId, b.IngredientId) < 0);
            }
        }
    }

    [Fact]
    public void Rank_values_are_clamped_to_zero_through_three()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.All(r.Recommendations, row =>
        {
            Assert.InRange(row.GateAwarePriorityRank, 0, 3);
        });
    }

    [Fact]
    public void Hot_lane_rows_carry_HotLaneClusterAppearances_count()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        // Cluster A and cluster B don't share ingredients, so each hot-lane
        // ingredient appears in exactly 1 hot-lane cluster.
        Assert.All(r.Recommendations.Where(x => x.InHotLaneCore),
            row => Assert.Equal(1, row.HotLaneClusterAppearances));
        Assert.All(r.Recommendations.Where(x => !x.InHotLaneCore),
            row => Assert.Equal(0, row.HotLaneClusterAppearances));
    }

    [Fact]
    public void Inner_reports_passed_through_intact()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.Same(prewarm, r.InnerPrewarmReport);
        Assert.Same(hotLane, r.InnerHotLaneReport);
    }

    [Fact]
    public void OriginalRank_and_OriginalScore_preserve_inner_5_5d6_values()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        var innerById = prewarm.Recommendations.ToDictionary(x => x.IngredientId, StringComparer.Ordinal);
        foreach (var row in r.Recommendations)
        {
            // Newcomer-from-hot-lane rows have OriginalRank=-1 and aren't in inner output.
            if (row.OriginalRank == -1)
            {
                Assert.False(innerById.ContainsKey(row.IngredientId));
                continue;
            }
            Assert.True(innerById.ContainsKey(row.IngredientId));
            var src = innerById[row.IngredientId];
            Assert.Equal(src.ClusterPriorityRank, row.OriginalRank);
            Assert.Equal(src.Score, row.OriginalScore);
            Assert.Equal(src.RecencyCount, row.RecencyCount);
            Assert.Equal(src.CoOccurrenceJobCount, row.CoOccurrenceJobCount);
        }
    }

    [Fact]
    public void MaxRecommendations_caps_output_size()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));

        var capped = GateAwarePrewarmProjector.Project(
            prewarm, hotLane, plan, new GateAwarePrewarmPolicy(MaxRecommendations: 2));

        Assert.Equal(2, capped.Recommendations.Count);
        Assert.Equal(2, capped.RecommendationCount);
        // Top 2 should both be hot-lane core (rank 0).
        Assert.All(capped.Recommendations, row => Assert.Equal(0, row.GateAwarePriorityRank));
    }

    [Fact]
    public void MaxRecommendations_validates_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GateAwarePrewarmPolicy(MaxRecommendations: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GateAwarePrewarmPolicy(MaxRecommendations: -5));
    }

    [Fact]
    public void Empty_inner_prewarm_report_with_hot_lane_still_surfaces_hot_lane_core_as_newcomers()
    {
        var (plan, _, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));

        // Build an artificial "empty" inner prewarm report — same shape as 5.5d6
        // would emit with no jobs queued. This exercises rule #5.
        var emptyInner = new ClusterInformedPrewarmReport(
            InnerReport:                AssetPrewarmReport.Empty("no data"),
            ClusterCoreIngredientCount: 0,
            SelectedJobIngredientCount: 0,
            RecommendationCount:        0,
            Recommendations:            Array.Empty<ClusterInformedPrewarmRecommendation>(),
            Reason:                     "synthetic empty");

        var r = GateAwarePrewarmProjector.Project(emptyInner, hotLane, plan);

        Assert.True(r.HotLaneCoreIngredientCount >= 6); // a,b,c,x,y,z at minimum
        Assert.All(r.Recommendations, row => Assert.True(row.InHotLaneCore));
        Assert.All(r.Recommendations, row => Assert.Equal(0, row.GateAwarePriorityRank));
        Assert.All(r.Recommendations, row => Assert.Equal(-1, row.OriginalRank));
        Assert.All(r.Recommendations, row => Assert.Equal(1.0, row.Score));
    }

    [Fact]
    public void Empty_hot_lane_with_inner_recommendations_yields_pure_demotion()
    {
        // Manual-review everywhere → no hot-lane.
        var (plan, prewarm, _, hotLane) = RunChain(
            p => p.ClusterSelections.SelectMany(s => s.JobIds)
                  .ToDictionary(id => id, _ => AutoApprovalDecision.ManualReview),
            p => ImminentDeadlines(p));

        Assert.Empty(hotLane.HotLaneClusterIds);

        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.Equal(0, r.HotLaneCoreIngredientCount);
        Assert.All(r.Recommendations, row => Assert.False(row.InHotLaneCore));
        Assert.All(r.Recommendations, row => Assert.Equal(row.OriginalRank + 1, row.GateAwarePriorityRank));
    }

    [Fact]
    public void Hot_lane_promotes_above_a_score_one_inferred_row()
    {
        // Even a recency-1.0 inferred row would not outrank a hot-lane core row.
        // We construct an artificial inner with a high-score inferred row to prove this.
        var (plan, _, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));

        var artificialInner = new ClusterInformedPrewarmReport(
            InnerReport: AssetPrewarmReport.Empty("synthetic"),
            ClusterCoreIngredientCount: 0,
            SelectedJobIngredientCount: 0,
            RecommendationCount:        1,
            Recommendations: new[]
            {
                new ClusterInformedPrewarmRecommendation(
                    IngredientId:         "zzz_inferred",
                    Score:                1.0,
                    ClusterPriorityRank:  2,
                    InSharedClusterCore:  false,
                    DirectlyQueued:       false,
                    ClusterAppearances:   0,
                    RecencyCount:         5,
                    CoOccurrenceJobCount: 3,
                    Reason:               "synthetic inferred row"),
            },
            Reason: "synthetic");

        var r = GateAwarePrewarmProjector.Project(artificialInner, hotLane, plan);

        var top = r.Recommendations[0];
        Assert.Equal(0, top.GateAwarePriorityRank);
        Assert.True(top.InHotLaneCore);

        var inferred = r.Recommendations.First(x => x.IngredientId == "zzz_inferred");
        Assert.Equal(3, inferred.GateAwarePriorityRank);   // 2 + 1 demotion
        Assert.False(inferred.InHotLaneCore);
    }

    [Fact]
    public void AppliedPolicy_reference_equal_default()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);
        Assert.Same(GateAwarePrewarmPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_reference_equal_custom()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var custom = new GateAwarePrewarmPolicy(MaxRecommendations: 5);
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Determinism_same_inputs_same_outputs()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var a = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);
        var b = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.Equal(a.Reason, b.Reason);
        Assert.Equal(a.RecommendationCount, b.RecommendationCount);
        Assert.Equal(a.HotLaneCoreIngredientCount, b.HotLaneCoreIngredientCount);
        for (int i = 0; i < a.Recommendations.Count; i++)
        {
            Assert.Equal(a.Recommendations[i].IngredientId, b.Recommendations[i].IngredientId);
            Assert.Equal(a.Recommendations[i].GateAwarePriorityRank, b.Recommendations[i].GateAwarePriorityRank);
            Assert.Equal(a.Recommendations[i].Score, b.Recommendations[i].Score);
            Assert.Equal(a.Recommendations[i].InHotLaneCore, b.Recommendations[i].InHotLaneCore);
            Assert.Equal(a.Recommendations[i].Reason, b.Recommendations[i].Reason);
        }
    }

    [Fact]
    public void Reason_string_carries_namespace_and_diagnostics()
    {
        var (plan, prewarm, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var r = GateAwarePrewarmProjector.Project(prewarm, hotLane, plan);

        Assert.StartsWith("VL.cog.gate.prewarm", r.Reason);
        Assert.All(r.Recommendations, row => Assert.StartsWith("VL.cog.gate.prewarm", row.Reason));
        Assert.Contains("hot-lane-clusters=", r.Reason);
        Assert.Contains("emitted=", r.Reason);
    }

    [Fact]
    public void All_hot_lane_core_ingredients_surface_even_above_cap_when_inner_lacks_them()
    {
        // Artificial empty inner + cap below the hot-lane-core count → ranking
        // still emits rank-0 rows up to the cap (no rank-0 row dropped to rank-1+).
        var (plan, _, _, hotLane) = RunChain(AllAutoApprove, p => ImminentDeadlines(p));
        var emptyInner = new ClusterInformedPrewarmReport(
            InnerReport:                AssetPrewarmReport.Empty("synthetic"),
            ClusterCoreIngredientCount: 0,
            SelectedJobIngredientCount: 0,
            RecommendationCount:        0,
            Recommendations:            Array.Empty<ClusterInformedPrewarmRecommendation>(),
            Reason:                     "synthetic empty");

        var r = GateAwarePrewarmProjector.Project(emptyInner, hotLane, plan,
            new GateAwarePrewarmPolicy(MaxRecommendations: 3));

        Assert.Equal(3, r.Recommendations.Count);
        Assert.All(r.Recommendations, row => Assert.Equal(0, row.GateAwarePriorityRank));
    }
}
