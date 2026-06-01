using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>5.5d: cluster-aware budget planner — three-way fusion of 5.5 + 5.4e + 5.2.</summary>
public class ClusterAwareBudgetPlannerTests
{
    private static Guid J(int n) =>
        Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static ClusterAwareJobCandidate Cand(
        int idx,
        long baseMs,
        double priority,
        IEnumerable<string> ingredients,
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

    /// <summary>Build a BottleneckReport with one stage having a known mean/P95.</summary>
    private static BottleneckReport ReportWith(string stage, double meanMs, long p95Ms)
    {
        var stats = new Dictionary<string, StageStatistics>(StringComparer.Ordinal)
        {
            [stage] = new StageStatistics(
                Stage:        stage,
                SampleCount:  10,
                MeanMs:       meanMs,
                P50Ms:        (long)meanMs,
                P95Ms:        p95Ms,
                P99Ms:        p95Ms,
                MaxMs:        p95Ms,
                TotalMs:      (long)(meanMs * 10),
                ShareOfTotal: 1.0),
        };
        return new BottleneckReport(
            WindowStart:          DateTimeOffset.UtcNow.AddHours(-1),
            WindowEnd:            DateTimeOffset.UtcNow,
            TotalSamples:         10,
            Statistics:           stats,
            RankedByMean:         new[] { stats[stage] },
            RankedByP95:          new[] { stats[stage] },
            RankedByTotalImpact:  new[] { stats[stage] },
            IdentifiedBottleneck: stage,
            Reason:               "test");
    }

    private static BottleneckReport EmptyReport() =>
        BottleneckReport.Empty(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow,
            "no data");

    // ─── Empty / shape ─────────────────────────────────────────────────

    [Fact]
    public void Empty_input_yields_empty_plan()
    {
        var r = ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport());

        r.CandidatesConsidered.Should().Be(0);
        r.JobsSelected.Should().Be(0);
        r.ClustersSelected.Should().Be(0);
        r.SelectedJobIds.Should().BeEmpty();
        r.SelectedClusterIds.Should().BeEmpty();
        r.ClusterSelections.Should().BeEmpty();
        r.PadDecisions.Should().BeEmpty();
        r.RemainingBudgetMs.Should().Be(r.BudgetMs);
    }

    // ─── Atomicity ─────────────────────────────────────────────────────

    [Fact]
    public void Cluster_is_atomic_all_members_or_none()
    {
        // 3 nearly-identical mythological jobs — they will cluster
        var cands = new[]
        {
            Cand(1, baseMs: 60 * 60_000, priority: 0.9, new[] { "vishnu", "lakshmi", "garuda" }),
            Cand(2, baseMs: 60 * 60_000, priority: 0.9, new[] { "vishnu", "lakshmi", "garuda" }),
            Cand(3, baseMs: 60 * 60_000, priority: 0.9, new[] { "vishnu", "lakshmi", "garuda" }),
        };
        // Budget large enough for the WHOLE cluster (3 × 60min = 180min) — comfortably fits.
        var policy = new ClusterAwareBudgetPolicy(
            BudgetMs:                4L * 60L * 60_000L,
            PadCoefficient:          0,                  // no padding noise
            DiscountPerSharedIngredient: 0);             // no amortisation noise

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        r.ClustersSelected.Should().Be(1);
        r.JobsSelected.Should().Be(3);
        r.SelectedJobIds.Should().BeEquivalentTo(new[] { J(1), J(2), J(3) });
    }

    [Fact]
    public void Cluster_too_big_for_budget_is_rejected_atomically()
    {
        // 3 × 60min cluster = 180min total; budget only 90min — cluster cannot fit atomically.
        var cands = new[]
        {
            Cand(1, baseMs: 60 * 60_000, priority: 0.9, new[] { "a", "b", "c" }),
            Cand(2, baseMs: 60 * 60_000, priority: 0.9, new[] { "a", "b", "c" }),
            Cand(3, baseMs: 60 * 60_000, priority: 0.9, new[] { "a", "b", "c" }),
        };
        var policy = new ClusterAwareBudgetPolicy(
            BudgetMs:                90L * 60_000L,      // 90min
            PadCoefficient:          0,
            DiscountPerSharedIngredient: 0);             // no discount → atomic too-big

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        // Cluster of 3 totals 180min > 90min budget → cluster rejected atomically.
        // Each individual job is 60min and would fit, BUT it lives inside an atomic cluster.
        r.ClustersSelected.Should().Be(0);
        r.JobsSelected.Should().Be(0);
    }

    // ─── Unclustered jobs become singleton atoms ───────────────────────

    [Fact]
    public void Unclustered_job_is_singleton_with_zero_discount()
    {
        // Two unrelated jobs (no overlap) → no cluster of size ≥ 2 → both unclustered.
        var cands = new[]
        {
            Cand(1, baseMs: 30 * 60_000, priority: 0.9, new[] { "alpha" }),
            Cand(2, baseMs: 30 * 60_000, priority: 0.9, new[] { "beta" }),
        };
        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(PadCoefficient: 0));

        // Both should be selected as singletons (each fits in default 4h budget)
        r.JobsSelected.Should().Be(2);
        r.ClustersSelected.Should().Be(2);
        r.ClusterSelections.Should().AllSatisfy(cs =>
            cs.AppliedDiscount.Should().Be(0.0));
        r.ClusterSelections.Should().AllSatisfy(cs =>
            cs.SharedIngredientCount.Should().Be(0));
        r.ClusterSelections.Should().AllSatisfy(cs =>
            cs.AmortisedSavingsMs.Should().Be(0));
    }

    // ─── Discount math ─────────────────────────────────────────────────

    [Fact]
    public void Discount_grows_linearly_with_shared_ingredient_count()
    {
        // 3 identical jobs with 5 shared ingredients → discount = min(0.30, 5×0.02) = 0.10
        // sumPadded = 3 × 60min = 180min; effective = 180 × 0.90 = 162min
        var cands = Enumerable.Range(1, 3)
            .Select(i => Cand(i, baseMs: 60 * 60_000, priority: 0.5,
                new[] { "a", "b", "c", "d", "e" }))
            .ToList();
        var policy = new ClusterAwareBudgetPolicy(
            PadCoefficient:              0,
            DiscountPerSharedIngredient: 0.02,
            MaxClusterDiscount:          0.30);

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        r.ClusterSelections.Should().HaveCount(1);
        var cl = r.ClusterSelections[0];
        cl.SharedIngredientCount.Should().Be(5);
        cl.AppliedDiscount.Should().BeApproximately(0.10, 1e-9);
        cl.SumPaddedDurationMs.Should().Be(180L * 60_000L);
        cl.EffectiveCostMs.Should().Be(162L * 60_000L); // 180 × 0.9
        cl.AmortisedSavingsMs.Should().Be(18L * 60_000L);
    }

    [Fact]
    public void Discount_caps_at_max_cluster_discount()
    {
        // 50 shared ingredients × 0.02 = 1.00 raw → must clamp to MaxClusterDiscount=0.30
        var ingredients = Enumerable.Range(0, 50).Select(i => $"ing_{i:D2}").ToArray();
        var cands = Enumerable.Range(1, 2)
            .Select(i => Cand(i, baseMs: 60 * 60_000, priority: 0.5, ingredients))
            .ToList();
        var policy = new ClusterAwareBudgetPolicy(
            PadCoefficient:              0,
            DiscountPerSharedIngredient: 0.02,
            MaxClusterDiscount:          0.30);

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        r.ClusterSelections[0].AppliedDiscount.Should().Be(0.30);
        // 2 × 60min = 120min; effective = 120 × 0.70 = 84min
        r.ClusterSelections[0].EffectiveCostMs.Should().Be(84L * 60_000L);
    }

    [Fact]
    public void Zero_discount_preserves_padded_costs()
    {
        // Identity property: at DiscountPerSharedIngredient=0 the effective cost equals padded.
        var cands = Enumerable.Range(1, 4)
            .Select(i => Cand(i, baseMs: 30 * 60_000, priority: 0.5,
                new[] { "shared1", "shared2", "shared3" }))
            .ToList();
        var policy = new ClusterAwareBudgetPolicy(
            PadCoefficient:              0,
            DiscountPerSharedIngredient: 0);

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        r.ClusterSelections[0].EffectiveCostMs.Should()
            .Be(r.ClusterSelections[0].SumPaddedDurationMs);
        r.ClusterSelections[0].AmortisedSavingsMs.Should().Be(0);
        r.TotalAmortisedSavingsMs.Should().Be(0);
    }

    // ─── Padding still applies (5.4e fusion) ───────────────────────────

    [Fact]
    public void High_tail_stage_inflates_padded_total()
    {
        // Stage with P95/Mean = 2.0 → multiplier at α=0.5 = 1.5
        var report = ReportWith("render", meanMs: 100, p95Ms: 200);
        var cands = Enumerable.Range(1, 2)
            .Select(i => Cand(i, baseMs: 60_000, priority: 0.5,
                new[] { "a", "b", "c" }, stage: "render"))
            .ToList();
        var policy = new ClusterAwareBudgetPolicy(
            PadCoefficient:              0.5,
            DiscountPerSharedIngredient: 0);

        var r = ClusterAwareBudgetPlanner.Plan(cands, report, policy);

        // Each base = 60_000ms × 1.5 = 90_000ms → cluster sum padded = 180_000ms
        r.ClusterSelections[0].SumBaseDurationMs.Should().Be(120_000);
        r.ClusterSelections[0].SumPaddedDurationMs.Should().Be(180_000);
        r.PadDecisions.Should().AllSatisfy(pd =>
            pd.AppliedMultiplier.Should().BeApproximately(1.5, 1e-9));
    }

    // ─── Never overruns budget ─────────────────────────────────────────

    [Fact]
    public void Total_effective_cost_never_exceeds_budget()
    {
        var rng = new Random(20260501);
        var cands = new List<ClusterAwareJobCandidate>();
        for (var i = 1; i <= 25; i++)
        {
            // Pick 1..3 ingredients from a small pool so some clusters form
            var ings = new HashSet<string>(StringComparer.Ordinal);
            var n = 1 + rng.Next(3);
            for (var k = 0; k < n; k++) ings.Add($"ing_{rng.Next(6)}");
            cands.Add(new ClusterAwareJobCandidate(
                JobId:                  J(i),
                BaseEstimatedDurationMs:5L * 60_000L * (1 + rng.Next(20)), // 5–100min
                PriorityScore:          rng.NextDouble(),
                PrimaryStage:           "render",
                Intent:                 UserRenderIntent.Parallax2_5D,
                Mode:                   RenderMode.Parallax2_5D,
                IngredientIds:          ings));
        }

        var report = ReportWith("render", meanMs: 100, p95Ms: 150);
        var policy = new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60_000L); // 4h

        var r = ClusterAwareBudgetPlanner.Plan(cands, report, policy);

        r.TotalEffectiveCostMs.Should().BeLessThanOrEqualTo(r.BudgetMs);
        r.RemainingBudgetMs.Should().Be(r.BudgetMs - r.TotalEffectiveCostMs);
        r.RemainingBudgetMs.Should().BeGreaterThanOrEqualTo(0);
    }

    // ─── Cluster wins over singletons when discount makes it cheaper ──

    [Fact]
    public void Discount_can_make_cluster_more_attractive_than_singletons()
    {
        // Two jobs with high overlap → cluster of 2 with maxed discount.
        // Same total wall-clock as two singletons of equivalent size, BUT cheaper effective cost.
        var ingredients = Enumerable.Range(0, 50).Select(i => $"ing_{i:D2}").ToArray();
        var clusterJobs = new[]
        {
            Cand(1, baseMs: 60 * 60_000, priority: 0.5, ingredients),
            Cand(2, baseMs: 60 * 60_000, priority: 0.5, ingredients),
        };
        var policy = new ClusterAwareBudgetPolicy(
            BudgetMs:                    100L * 60_000L,  // 100min — cluster effective fits, raw doesn't
            PadCoefficient:              0,
            DiscountPerSharedIngredient: 0.02,
            MaxClusterDiscount:          0.30);

        var r = ClusterAwareBudgetPlanner.Plan(clusterJobs, EmptyReport(), policy);

        // Cluster effective = 120min × 0.70 = 84min ≤ 100min → fits.
        // Raw padded = 120min > 100min → without discount it would NOT fit.
        r.ClustersSelected.Should().Be(1);
        r.JobsSelected.Should().Be(2);
        r.TotalEffectiveCostMs.Should().Be(84L * 60_000L);
        r.TotalAmortisedSavingsMs.Should().Be(36L * 60_000L);
    }

    // ─── No-stats fallback ─────────────────────────────────────────────

    [Fact]
    public void Empty_report_uses_no_stats_fallback()
    {
        var cands = new[]
        {
            Cand(1, baseMs: 60_000, priority: 0.5, new[] { "x" }, stage: "render"),
            Cand(2, baseMs: 60_000, priority: 0.5, new[] { "y" }, stage: "render"),
        };
        var policy = new ClusterAwareBudgetPolicy(
            PadCoefficient:           0.5,
            NoStatsFallbackMultiplier:1.5);

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        r.PadDecisions.Should().AllSatisfy(pd =>
            pd.AppliedMultiplier.Should().BeApproximately(1.5, 1e-9));
        r.PadDecisions.Should().AllSatisfy(pd =>
            pd.PaddedEstimatedDurationMs.Should().Be(90_000));
    }

    // ─── Pass-through transparency ─────────────────────────────────────

    [Fact]
    public void Affinity_report_is_surfaced_on_plan()
    {
        var cands = new[]
        {
            Cand(1, baseMs: 30 * 60_000, priority: 0.5, new[] { "a", "b", "c" }),
            Cand(2, baseMs: 30 * 60_000, priority: 0.5, new[] { "a", "b", "c" }),
            Cand(3, baseMs: 30 * 60_000, priority: 0.5, new[] { "totally", "different" }),
        };
        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport());

        r.AffinityReport.Should().NotBeNull();
        r.AffinityReport.ClusterCount.Should().Be(1);
        r.AffinityReport.ClusteredJobCount.Should().Be(2);
        r.AffinityReport.UnclusteredJobCount.Should().Be(1);
    }

    [Fact]
    public void Pad_decisions_cover_every_candidate()
    {
        var cands = Enumerable.Range(1, 7)
            .Select(i => Cand(i, baseMs: 30_000, priority: 0.5, new[] { $"ing_{i}" }))
            .ToList();
        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport());

        r.PadDecisions.Should().HaveCount(7);
        r.PadDecisions.Select(pd => pd.JobId).Should()
            .BeEquivalentTo(cands.Select(c => c.JobId));
    }

    // ─── Determinism ───────────────────────────────────────────────────

    [Fact]
    public void Deterministic_same_input_same_output()
    {
        var cands = Enumerable.Range(1, 10)
            .Select(i => Cand(i, baseMs: 5 * 60_000, priority: 0.5,
                new[] { "shared", $"private_{i % 3}" }))
            .ToList();

        var r1 = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport());
        var r2 = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport());

        r1.SelectedJobIds.Should().Equal(r2.SelectedJobIds);
        r1.SelectedClusterIds.Should().Equal(r2.SelectedClusterIds);
        r1.TotalEffectiveCostMs.Should().Be(r2.TotalEffectiveCostMs);
        r1.TotalAmortisedSavingsMs.Should().Be(r2.TotalAmortisedSavingsMs);
    }

    // ─── Cluster ordering ──────────────────────────────────────────────

    [Fact]
    public void Selected_cluster_ids_returned_in_ascending_order()
    {
        // Build 3 small clusters, each with different ingredient sets to keep them disjoint
        var cands = new List<ClusterAwareJobCandidate>();
        // cluster A (mythological)
        for (var i = 1; i <= 2; i++)
            cands.Add(Cand(i, baseMs: 10 * 60_000, priority: 0.9, new[] { "vishnu", "lakshmi" }));
        // cluster B (kids) — different intent partition
        for (var i = 3; i <= 4; i++)
            cands.Add(Cand(i, baseMs: 10 * 60_000, priority: 0.9, new[] { "panda", "monkey" },
                intent: UserRenderIntent.KidsAnimated));
        // cluster C (news) — different intent partition
        for (var i = 5; i <= 6; i++)
            cands.Add(Cand(i, baseMs: 10 * 60_000, priority: 0.9, new[] { "intro", "outro" },
                intent: UserRenderIntent.NewsExplainer));

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(PadCoefficient: 0));

        r.ClustersSelected.Should().Be(3);
        r.SelectedClusterIds.Should().BeInAscendingOrder();
        r.SelectedJobIds.Should().BeInAscendingOrder();
    }

    // ─── Realistic three-tier scenario ─────────────────────────────────

    [Fact]
    public void Realistic_mythological_news_kids_scenario()
    {
        var cands = new List<ClusterAwareJobCandidate>();
        // 4 mythological — high priority, sharing 3 ingredients
        for (var i = 1; i <= 4; i++)
            cands.Add(Cand(i, baseMs: 30 * 60_000, priority: 0.9,
                new[] { "vishnu", "lakshmi", "garuda" },
                intent: UserRenderIntent.MythologicalEpic));
        // 3 news — medium priority, sharing 2 ingredients
        for (var i = 10; i <= 12; i++)
            cands.Add(Cand(i, baseMs: 15 * 60_000, priority: 0.5,
                new[] { "intro", "outro" },
                intent: UserRenderIntent.NewsExplainer));
        // 2 lonely kids — low priority, no clustering
        cands.Add(Cand(20, baseMs: 20 * 60_000, priority: 0.3, new[] { "panda" },
            intent: UserRenderIntent.KidsAnimated));
        cands.Add(Cand(21, baseMs: 20 * 60_000, priority: 0.3, new[] { "monkey" },
            intent: UserRenderIntent.KidsAnimated));

        var policy = new ClusterAwareBudgetPolicy(
            BudgetMs:                    4L * 60L * 60_000L,
            PadCoefficient:              0,
            DiscountPerSharedIngredient: 0.05);

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(), policy);

        // All 9 jobs fit comfortably: 4×30 + 3×15 + 2×20 = 205min < 240min budget
        r.JobsSelected.Should().Be(9);
        // 2 real clusters (mytho, news) + 2 singletons (the 2 kids jobs)
        r.AffinityReport.ClusterCount.Should().Be(2);
        r.ClustersSelected.Should().Be(4); // 2 clusters + 2 singletons
        r.TotalAmortisedSavingsMs.Should().BeGreaterThan(0);
        r.RemainingBudgetMs.Should().BeGreaterThanOrEqualTo(0);
    }

    // ─── ClusterSelection list completeness ────────────────────────────

    [Fact]
    public void All_atoms_appear_in_cluster_selections_list_selected_or_not()
    {
        // 4×30min cluster = 120min; 1 lonely 200min job
        // Budget 130min → cluster (120) fits, lonely (200) doesn't
        var cands = new List<ClusterAwareJobCandidate>();
        for (var i = 1; i <= 4; i++)
            cands.Add(Cand(i, baseMs: 30 * 60_000, priority: 0.5,
                new[] { "shared1", "shared2" }));
        cands.Add(Cand(20, baseMs: 200 * 60_000, priority: 0.5, new[] { "lonely" }));

        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(
                BudgetMs:                    130L * 60_000L,
                PadCoefficient:              0,
                DiscountPerSharedIngredient: 0));

        // 1 cluster of 4 + 1 singleton = 2 atoms total
        r.ClusterSelections.Should().HaveCount(2);
        r.ClusterSelections.Count(cs => cs.Selected).Should().Be(1);
        r.ClusterSelections.Count(cs => !cs.Selected).Should().Be(1);
        // The big lonely singleton is the rejected one
        var rejected = r.ClusterSelections.Single(cs => !cs.Selected);
        rejected.JobIds.Should().Equal(J(20));
    }

    // ─── ClusterPriorityScore = mean of member priorities ──────────────

    [Fact]
    public void Cluster_priority_is_mean_of_member_priorities()
    {
        var cands = new[]
        {
            Cand(1, baseMs: 10_000, priority: 0.4, new[] { "a", "b", "c" }),
            Cand(2, baseMs: 10_000, priority: 0.6, new[] { "a", "b", "c" }),
            Cand(3, baseMs: 10_000, priority: 0.8, new[] { "a", "b", "c" }),
        };
        var r = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(PadCoefficient: 0));

        r.ClusterSelections.Should().HaveCount(1);
        // mean of 0.4, 0.6, 0.8 = 0.6
        r.ClusterSelections[0].ClusterPriorityScore.Should().BeApproximately(0.6, 1e-9);
    }

    // ─── Input guards ──────────────────────────────────────────────────

    [Fact]
    public void Throws_on_null_candidates()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(null!, EmptyReport());
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Throws_on_null_bottleneck_report()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(), null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Throws_on_non_positive_budget()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Throws_on_negative_pad_coefficient()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport(),
            new ClusterAwareBudgetPolicy(PadCoefficient: -0.01));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Throws_on_negative_discount_per_shared()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport(),
            new ClusterAwareBudgetPolicy(DiscountPerSharedIngredient: -0.01));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Throws_on_max_cluster_discount_at_or_above_one()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport(),
            new ClusterAwareBudgetPolicy(MaxClusterDiscount: 1.0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Throws_on_no_stats_fallback_above_max_pad()
    {
        Action act = () => ClusterAwareBudgetPlanner.Plan(
            Array.Empty<ClusterAwareJobCandidate>(),
            EmptyReport(),
            new ClusterAwareBudgetPolicy(
                MaxPadMultiplier:          2.0,
                NoStatsFallbackMultiplier: 2.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ─── Namespace lint ────────────────────────────────────────────────

    [Fact]
    public void All_5_5d_types_live_in_video_lab_namespace()
    {
        typeof(ClusterAwareJobCandidate).Namespace.Should()
            .Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ClusterSelection).Namespace.Should()
            .Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ClusterAwareBudgetPolicy).Namespace.Should()
            .Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ClusterAwareBudgetPlan).Namespace.Should()
            .Be("SharedLibrary.Intelligence.VideoLab");
        typeof(ClusterAwareBudgetPlanner).Namespace.Should()
            .Be("SharedLibrary.Intelligence.VideoLab");
    }
}
