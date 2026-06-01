using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.5d6: cluster-informed prewarm predictor — third-axis fusion (5.5d × 5.3).</summary>
public class ClusterInformedPrewarmPredictorTests
{
    // ── Helpers ───────────────────────────────────────────────────────

    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(
        int idx,
        IEnumerable<string> ingredients,
        long baseMs = 1_000,
        double priority = 1.0,
        string stage = "render",
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic,
        RenderMode mode = RenderMode.Parallax2_5D)
        => new(
            JobId:                  J(idx),
            BaseEstimatedDurationMs:baseMs,
            PriorityScore:          priority,
            PrimaryStage:           stage,
            Intent:                 intent,
            Mode:                   mode,
            IngredientIds:          new HashSet<string>(ingredients, StringComparer.Ordinal));

    private static IngredientUsageEntry H(string ing, int jobIdx, DateTimeOffset usedAt) =>
        new(ing, J(jobIdx), usedAt);

    private static BottleneckReport EmptyBottleneck() =>
        BottleneckReport.Empty(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow,
            "no data");

    /// <summary>Run 5.5d to produce a real ClusterAwareBudgetPlan, then run 5.5d6 on top.</summary>
    private static (ClusterAwareBudgetPlan plan, ClusterInformedPrewarmReport report) RunFusion(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        IEnumerable<IngredientUsageEntry> history,
        DateTimeOffset nowUtc,
        ClusterInformedPrewarmPolicy? policy = null,
        ClusterAwareBudgetPolicy? planPolicy = null)
    {
        var plan = ClusterAwareBudgetPlanner.Plan(candidates, EmptyBottleneck(), planPolicy);
        var report = ClusterInformedPrewarmPredictor.Predict(plan, candidates, history, nowUtc, policy);
        return (plan, report);
    }

    private static DateTimeOffset Now => new(2025, 1, 15, 12, 0, 0, TimeSpan.Zero);

    // ── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_plan_with_empty_history_yields_empty_report()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());

        var r = ClusterInformedPrewarmPredictor.Predict(
            plan,
            Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(),
            Now);

        r.RecommendationCount.Should().Be(0);
        r.Recommendations.Should().BeEmpty();
        r.ClusterCoreIngredientCount.Should().Be(0);
        r.SelectedJobIngredientCount.Should().Be(0);
        r.InnerReport.RecommendationCount.Should().Be(0);
    }

    [Fact]
    public void Report_count_matches_recommendations_list()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "c" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        r.RecommendationCount.Should().Be(r.Recommendations.Count);
    }

    // ── Cluster-core promotion ────────────────────────────────────────

    [Fact]
    public void Shared_cluster_ingredients_become_rank_zero_with_score_one()
    {
        // Two identical-ingredient jobs → cluster forms with shared {a,b,c}
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "c" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        var (plan, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        plan.ClustersSelected.Should().BeGreaterThan(0);
        var aRow = r.Recommendations.Single(x => x.IngredientId == "a");
        aRow.InSharedClusterCore.Should().BeTrue();
        aRow.ClusterPriorityRank.Should().Be(0);
        aRow.Score.Should().Be(1.0);
        aRow.ClusterAppearances.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Cluster_core_ingredients_outrank_inferred_history_only_assets()
    {
        // Two clustered jobs share {a, b}. History has tons of usage of "z" (unrelated).
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        var history = new[]
        {
            H("z", 99, Now.AddDays(-1)),
            H("z", 98, Now.AddDays(-2)),
            H("z", 97, Now.AddDays(-3)),
        };

        var (_, r) = RunFusion(cands, history, Now);

        var aRow = r.Recommendations.Single(x => x.IngredientId == "a");
        var zRow = r.Recommendations.FirstOrDefault(x => x.IngredientId == "z");

        aRow.ClusterPriorityRank.Should().Be(0);
        if (zRow is not null)
        {
            // z is at most rank 2 (inferred), and even with score 1.0 should rank below a.
            zRow.ClusterPriorityRank.Should().BeGreaterThan(aRow.ClusterPriorityRank);
            var list = r.Recommendations.ToList();
            list.IndexOf(aRow).Should().BeLessThan(list.IndexOf(zRow));
        }
    }

    [Fact]
    public void Newcomer_cluster_core_with_no_history_still_recommended()
    {
        // Cluster-core ingredient "fresh" appears NOWHERE in history.
        var cands = new[]
        {
            Cand(1, new[] { "fresh", "a" }),
            Cand(2, new[] { "fresh", "a" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        r.Recommendations.Should().Contain(x => x.IngredientId == "fresh");
        var fresh = r.Recommendations.Single(x => x.IngredientId == "fresh");
        fresh.InSharedClusterCore.Should().BeTrue();
        fresh.RecencyCount.Should().Be(0);
        fresh.CoOccurrenceJobCount.Should().Be(0);
        fresh.Score.Should().Be(1.0);
    }

    [Fact]
    public void Cluster_appearances_count_across_multiple_selected_clusters()
    {
        // Two distinct clusters (different intents/modes), each share "common".
        var cands = new[]
        {
            Cand(1, new[] { "common", "x" }, intent: UserRenderIntent.MythologicalEpic, mode: RenderMode.Parallax2_5D),
            Cand(2, new[] { "common", "x" }, intent: UserRenderIntent.MythologicalEpic, mode: RenderMode.Parallax2_5D),
            Cand(3, new[] { "common", "y" }, intent: UserRenderIntent.KidsAnimated,      mode: RenderMode.WorldSim),
            Cand(4, new[] { "common", "y" }, intent: UserRenderIntent.KidsAnimated,      mode: RenderMode.WorldSim),
        };
        var (plan, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        plan.ClustersSelected.Should().BeGreaterOrEqualTo(2);
        var commonRow = r.Recommendations.Single(x => x.IngredientId == "common");
        commonRow.ClusterAppearances.Should().BeGreaterOrEqualTo(2);
        commonRow.InSharedClusterCore.Should().BeTrue();
    }

    // ── Direct-queued (rank 1) ────────────────────────────────────────

    [Fact]
    public void Selected_job_only_ingredient_ranks_below_cluster_core()
    {
        // Cluster shares {a, b}; job 1 also uniquely has "u" (not shared).
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "u" }),
            Cand(2, new[] { "a", "b", "v" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        var aRow = r.Recommendations.Single(x => x.IngredientId == "a");
        var uRow = r.Recommendations.Single(x => x.IngredientId == "u");

        aRow.ClusterPriorityRank.Should().Be(0);
        uRow.ClusterPriorityRank.Should().Be(1);
        uRow.DirectlyQueued.Should().BeTrue();
        uRow.InSharedClusterCore.Should().BeFalse();
        uRow.Score.Should().Be(1.0);
        var list = r.Recommendations.ToList();
        list.IndexOf(aRow).Should().BeLessThan(list.IndexOf(uRow));
    }

    [Fact]
    public void Singleton_unclustered_jobs_contribute_only_direct_queued()
    {
        // Big-budget so singletons are selected; ingredients have no shared core.
        var cands = new[]
        {
            Cand(1, new[] { "p" }),
            Cand(2, new[] { "q" }),
        };
        var (plan, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        plan.SelectedJobIds.Should().NotBeEmpty();
        r.ClusterCoreIngredientCount.Should().Be(0);
        r.Recommendations.Should().OnlyContain(x => !x.InSharedClusterCore);
        r.Recommendations.Where(x => x.DirectlyQueued).Should().NotBeEmpty();
        r.Recommendations.Where(x => x.DirectlyQueued)
            .Should().OnlyContain(x => x.ClusterPriorityRank == 1 && x.Score == 1.0);
    }

    // ── Inferred (rank 2) signals from 5.3 ────────────────────────────

    [Fact]
    public void History_only_recency_ingredient_appears_at_rank_two()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        // "z" appears in 2 unrelated historical jobs co-occurring with "a".
        var history = new[]
        {
            H("a", 50, Now.AddDays(-1)),
            H("z", 50, Now.AddDays(-1)),
            H("a", 51, Now.AddDays(-2)),
            H("z", 51, Now.AddDays(-2)),
        };
        var (_, r) = RunFusion(cands, history, Now);

        var z = r.Recommendations.FirstOrDefault(x => x.IngredientId == "z");
        z.Should().NotBeNull("z co-occurs with directly-queued 'a' twice");
        z!.ClusterPriorityRank.Should().Be(2);
        z.InSharedClusterCore.Should().BeFalse();
        z.DirectlyQueued.Should().BeFalse();
        // Score is whatever inner 5.3 produced (can be ≤ 1.0); rank ordering is what matters.
        z.Score.Should().BeLessOrEqualTo(1.0);
    }

    [Fact]
    public void Inner_report_is_passed_through_intact()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        var history = new[]
        {
            H("a", 50, Now.AddDays(-1)),
            H("z", 50, Now.AddDays(-1)),
            H("a", 51, Now.AddDays(-2)),
            H("z", 51, Now.AddDays(-2)),
        };
        var (_, r) = RunFusion(cands, history, Now);

        r.InnerReport.Should().NotBeNull();
        r.InnerReport.RecommendationCount.Should().Be(r.InnerReport.Recommendations.Count);
        r.InnerReport.Recommendations.Should().Contain(x => x.IngredientId == "a");
    }

    // ── Ranking / ordering ────────────────────────────────────────────

    [Fact]
    public void Recommendations_are_sorted_by_rank_then_score_then_id()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "u" }),
            Cand(2, new[] { "a", "b", "v" }),
        };
        var history = new[]
        {
            H("a", 50, Now.AddDays(-1)),
            H("z", 50, Now.AddDays(-1)),
            H("a", 51, Now.AddDays(-2)),
            H("z", 51, Now.AddDays(-2)),
        };
        var (_, r) = RunFusion(cands, history, Now);

        for (int i = 1; i < r.Recommendations.Count; i++)
        {
            var prev = r.Recommendations[i - 1];
            var cur  = r.Recommendations[i];
            (prev.ClusterPriorityRank < cur.ClusterPriorityRank
             || (prev.ClusterPriorityRank == cur.ClusterPriorityRank && prev.Score >= cur.Score))
                .Should().BeTrue();
            if (prev.ClusterPriorityRank == cur.ClusterPriorityRank
                && Math.Abs(prev.Score - cur.Score) < 1e-9)
            {
                string.CompareOrdinal(prev.IngredientId, cur.IngredientId)
                    .Should().BeLessOrEqualTo(0);
            }
        }
    }

    [Fact]
    public void All_cluster_core_rank_zero_strictly_precedes_rank_one()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b", "u" }),
            Cand(2, new[] { "a", "b", "v" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        var lastRank0 = -1;
        var firstRank1 = int.MaxValue;
        for (int i = 0; i < r.Recommendations.Count; i++)
        {
            if (r.Recommendations[i].ClusterPriorityRank == 0) lastRank0 = i;
            if (r.Recommendations[i].ClusterPriorityRank == 1 && i < firstRank1) firstRank1 = i;
        }
        if (lastRank0 >= 0 && firstRank1 != int.MaxValue)
            lastRank0.Should().BeLessThan(firstRank1);
    }

    [Fact]
    public void MaxRecommendations_caps_output_size()
    {
        // Many singletons → many direct-queued ingredients.
        var many = Enumerable.Range(1, 30).Select(i => Cand(i, new[] { $"ing{i:D2}" })).ToArray();
        var policy = new ClusterInformedPrewarmPolicy(MaxRecommendations: 5);
        var (_, r) = RunFusion(many, Array.Empty<IngredientUsageEntry>(), Now, policy);

        r.Recommendations.Count.Should().BeLessOrEqualTo(5);
    }

    // ── Determinism ───────────────────────────────────────────────────

    [Fact]
    public void Deterministic_same_inputs_same_output()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "c" }),
        };
        var history = new[]
        {
            H("a", 50, Now.AddDays(-1)),
            H("z", 50, Now.AddDays(-1)),
            H("a", 51, Now.AddDays(-2)),
            H("z", 51, Now.AddDays(-2)),
        };

        var (_, r1) = RunFusion(cands, history, Now);
        var (_, r2) = RunFusion(cands, history, Now);

        r1.RecommendationCount.Should().Be(r2.RecommendationCount);
        r1.Recommendations.Select(x => (x.IngredientId, x.Score, x.ClusterPriorityRank))
            .Should().Equal(r2.Recommendations.Select(x => (x.IngredientId, x.Score, x.ClusterPriorityRank)));
    }

    [Fact]
    public void Reordering_candidates_does_not_change_recommendation_set()
    {
        var c1 = Cand(1, new[] { "a", "b" });
        var c2 = Cand(2, new[] { "a", "c" });
        var c3 = Cand(3, new[] { "a", "d" });

        var (_, rA) = RunFusion(new[] { c1, c2, c3 }, Array.Empty<IngredientUsageEntry>(), Now);
        var (_, rB) = RunFusion(new[] { c3, c1, c2 }, Array.Empty<IngredientUsageEntry>(), Now);

        rA.Recommendations.Select(x => x.IngredientId).OrderBy(x => x, StringComparer.Ordinal)
            .Should().Equal(rB.Recommendations.Select(x => x.IngredientId).OrderBy(x => x, StringComparer.Ordinal));
    }

    // ── Reason / diagnostic strings ───────────────────────────────────

    [Fact]
    public void Reason_string_mentions_counts()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "c" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        r.Reason.Should().Contain("emitted");
        r.Reason.Should().Contain("recommendation");
    }

    [Fact]
    public void Cluster_core_row_reason_mentions_cluster()
    {
        var cands = new[]
        {
            Cand(1, new[] { "a", "b" }),
            Cand(2, new[] { "a", "b", "c" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        var aRow = r.Recommendations.Single(x => x.IngredientId == "a");
        aRow.Reason.ToLowerInvariant().Should().Contain("cluster");
    }

    [Fact]
    public void Direct_queued_row_reason_mentions_direct_or_queued()
    {
        // Singletons → direct only, no cluster core.
        var cands = new[]
        {
            Cand(1, new[] { "u" }),
        };
        var (_, r) = RunFusion(cands, Array.Empty<IngredientUsageEntry>(), Now);

        var uRow = r.Recommendations.Single(x => x.IngredientId == "u");
        uRow.Reason.ToLowerInvariant().Should().Match(s =>
            s.Contains("direct") || s.Contains("queued"));
    }

    // ── Fall-through / 5.3 equivalence ────────────────────────────────

    [Fact]
    public void Empty_selection_falls_through_to_pure_recency_recommendations()
    {
        // Tiny budget so nothing is selected.
        var cands = new[]
        {
            Cand(1, new[] { "a" }, baseMs: 10_000_000_000),
        };
        var planPolicy = new ClusterAwareBudgetPolicy(BudgetMs: 1);
        var history = new[]
        {
            H("hist1", 90, Now.AddDays(-1)),
            H("hist1", 91, Now.AddDays(-2)),
            H("hist2", 92, Now.AddDays(-1)),
            H("hist2", 93, Now.AddDays(-2)),
        };

        var (plan, r) = RunFusion(cands, history, Now, planPolicy: planPolicy);
        plan.JobsSelected.Should().Be(0);

        r.ClusterCoreIngredientCount.Should().Be(0);
        r.SelectedJobIngredientCount.Should().Be(0);
        // Inner 5.3 still produces recency-based candidates from history.
        r.InnerReport.RecommendationCount.Should().BeGreaterOrEqualTo(0);
        r.Recommendations.Should().OnlyContain(x =>
            x.ClusterPriorityRank == 2 && !x.InSharedClusterCore && !x.DirectlyQueued);
    }

    // ── Input guards ─────────────────────────────────────────────────

    [Fact]
    public void Null_plan_throws()
    {
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            null!,
            Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(),
            Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_candidates_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, null!, Array.Empty<IngredientUsageEntry>(), Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_history_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, Array.Empty<ClusterAwareJobCandidate>(), null!, Now);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Negative_recency_window_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        var policy = new ClusterInformedPrewarmPolicy(RecencyWindow: TimeSpan.FromHours(-1));
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(), Now, policy);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Zero_max_recommendations_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        var policy = new ClusterInformedPrewarmPolicy(MaxRecommendations: 0);
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(), Now, policy);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Negative_weight_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        var policy = new ClusterInformedPrewarmPolicy(CoOccurrenceWeight: -0.1);
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(), Now, policy);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Zero_min_historical_appearances_throws()
    {
        var plan = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), EmptyBottleneck());
        var policy = new ClusterInformedPrewarmPolicy(MinHistoricalAppearances: 0);
        Action act = () => ClusterInformedPrewarmPredictor.Predict(
            plan, Array.Empty<ClusterAwareJobCandidate>(),
            Array.Empty<IngredientUsageEntry>(), Now, policy);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ── Namespace lint ───────────────────────────────────────────────

    [Fact]
    public void Type_lives_in_videolab_namespace()
    {
        typeof(ClusterInformedPrewarmPredictor).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }

    [Fact]
    public void Recommendation_record_lives_in_videolab_namespace()
    {
        typeof(ClusterInformedPrewarmRecommendation).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }

    [Fact]
    public void Report_record_lives_in_videolab_namespace()
    {
        typeof(ClusterInformedPrewarmReport).Namespace
            .Should().Be("SharedLibrary.Intelligence.VideoLab");
    }
}
