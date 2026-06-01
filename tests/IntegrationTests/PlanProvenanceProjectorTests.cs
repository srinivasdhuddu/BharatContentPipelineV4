using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8b — Plan Provenance Chain locked properties.
/// TWELFTH FUSION. Per-job decision DNA.
/// </summary>
public class PlanProvenanceProjectorTests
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
        yield return Cand(5, new[] { "lonely" }, UserRenderIntent.KidsAnimated);
    }

    private static (ClusterAwareBudgetPlan plan,
                    GateAwareClusterPriorityReport gate,
                    TemporalHotLaneReport hotLane,
                    GateAwarePrewarmReport prewarm)
        BuildStack(
            Func<ClusterAwareBudgetPlan, IReadOnlyDictionary<Guid, AutoApprovalDecision>?> decisionsFor,
            Func<ClusterAwareBudgetPlan, IReadOnlyDictionary<Guid, DateTimeOffset>?> deadlinesFor)
    {
        var cands = TwoClusterCands().ToList();
        var plan = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L));
        var inner = ClusterInformedPrewarmPredictor.Predict(
            plan, cands, Array.Empty<IngredientUsageEntry>(), Now);
        var gate = GateAwareClusterPriorityProjector.Project(plan, decisionsFor(plan));
        var hotLane = TemporalHotLaneProjector.Project(gate, plan, deadlinesFor(plan), Now);
        var prewarm = GateAwarePrewarmProjector.Project(inner, hotLane, plan);
        return (plan, gate, hotLane, prewarm);
    }

    private static IReadOnlyDictionary<Guid, AutoApprovalDecision> AllAutoApprove(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.AutoApprove);

    private static IReadOnlyDictionary<Guid, DateTimeOffset> ImminentDeadlines(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

    [Fact]
    public void Null_inputs_throw()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        Assert.Throws<ArgumentNullException>(() => PlanProvenanceProjector.Project(null!, gate, hotLane, prewarm));
        Assert.Throws<ArgumentNullException>(() => PlanProvenanceProjector.Project(plan, null!, hotLane, prewarm));
        Assert.Throws<ArgumentNullException>(() => PlanProvenanceProjector.Project(plan, gate, null!, prewarm));
        Assert.Throws<ArgumentNullException>(() => PlanProvenanceProjector.Project(plan, gate, hotLane, null!));
    }

    [Fact]
    public void Policy_validates_top_k_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlanProvenancePolicy(CachePrewarmTopK: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlanProvenancePolicy(CachePrewarmTopK: -1));
    }

    [Fact]
    public void Default_excludes_rejected_jobs_and_includes_only_selected()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        var jobIdsInProvenance = r.JobProvenances.Select(jp => jp.JobId).ToHashSet();
        var selectedSet = plan.SelectedJobIds.ToHashSet();
        Assert.Equal(selectedSet, jobIdsInProvenance);
        Assert.All(r.JobProvenances, jp => Assert.True(jp.WasSelected));
    }

    [Fact]
    public void Include_rejected_emits_provenance_for_unselected_jobs_too()
    {
        // Set a tiny budget so some clusters are rejected.
        var cands = TwoClusterCands().ToList();
        var smallPlan = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 1)); // basically no jobs selected
        var inner = ClusterInformedPrewarmPredictor.Predict(smallPlan, cands, Array.Empty<IngredientUsageEntry>(), Now);
        var gate = GateAwareClusterPriorityProjector.Project(smallPlan, AllAutoApprove(smallPlan));
        var hotLane = TemporalHotLaneProjector.Project(gate, smallPlan, ImminentDeadlines(smallPlan), Now);
        var prewarm = GateAwarePrewarmProjector.Project(inner, hotLane, smallPlan);

        var rDefault = PlanProvenanceProjector.Project(smallPlan, gate, hotLane, prewarm);
        var rWithRejected = PlanProvenanceProjector.Project(smallPlan, gate, hotLane, prewarm,
            new PlanProvenancePolicy(IncludeRejectedJobs: true));

        Assert.True(rWithRejected.JobsWithProvenance > rDefault.JobsWithProvenance);
        var rejectedRow = rWithRejected.JobProvenances.FirstOrDefault(jp => !jp.WasSelected);
        Assert.NotNull(rejectedRow);
        Assert.Contains(rejectedRow!.Stamps, s => s.PrimitiveId == "5.5d" && s.Verdict == "rejected");
    }

    [Fact]
    public void Selected_job_has_full_six_stamp_chain()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        var firstSelected = r.JobProvenances.First();
        var primitiveIds = firstSelected.Stamps.Select(s => s.PrimitiveId).ToList();

        Assert.Contains("5.5", primitiveIds);
        Assert.Contains("5.5d", primitiveIds);
        Assert.Contains("5.7c6", primitiveIds);
        Assert.Contains("5.7c6d", primitiveIds);
        Assert.Contains("5.7c6e", primitiveIds);
    }

    [Fact]
    public void Stamps_appear_in_pipeline_order()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        // For a clustered selected job, order should be: 5.5 → (5.4e?) → 5.5d → 5.7c6 → 5.7c6d → 5.7c6e
        foreach (var jp in r.JobProvenances)
        {
            var ids = jp.Stamps.Select(s => s.PrimitiveId).ToList();
            int idx55  = ids.IndexOf("5.5");
            int idx55d = ids.IndexOf("5.5d");
            int idx7c6 = ids.IndexOf("5.7c6");
            int idx7c6d= ids.IndexOf("5.7c6d");
            int idx7c6e= ids.IndexOf("5.7c6e");
            // Each present stamp must be in monotonically increasing order.
            int prev = -1;
            foreach (var i in new[] { idx55, idx55d, idx7c6, idx7c6d, idx7c6e })
            {
                if (i < 0) continue;
                Assert.True(i > prev, $"stamp {ids[i]} out of order at index {i}");
                prev = i;
            }
        }
    }

    [Fact]
    public void Hot_laned_jobs_carry_hot_laned_verdict_in_temporal_stamp()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        var hotLanedJobs = r.JobProvenances.Where(jp => jp.WasHotLaned).ToList();
        Assert.NotEmpty(hotLanedJobs);
        Assert.All(hotLanedJobs, jp =>
        {
            var stamp = jp.Stamps.Single(s => s.PrimitiveId == "5.7c6d");
            Assert.Equal("hot-laned", stamp.Verdict);
        });
    }

    [Fact]
    public void No_deadlines_yields_not_hot_verdict_on_temporal_stamp()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, _ => null);
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        Assert.All(r.JobProvenances, jp =>
        {
            Assert.False(jp.WasHotLaned);
            var stamp = jp.Stamps.Single(s => s.PrimitiveId == "5.7c6d");
            Assert.Equal("not-hot", stamp.Verdict);
        });
    }

    [Fact]
    public void Cluster_id_matches_membership()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        foreach (var jp in r.JobProvenances)
        {
            var sel = plan.ClusterSelections.Single(s => s.JobIds.Contains(jp.JobId));
            Assert.Equal(sel.ClusterId, jp.ClusterId);
        }
    }

    [Fact]
    public void Cache_prewarm_top_k_hits_match_shared_ingredients()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        // Cluster A's shared ingredients {a,b,c} are all in the top-K of 5.7c6e (hot-lane core).
        var jp1 = r.JobProvenances.Single(j => j.JobId == J(1));
        Assert.Equal(3, jp1.CachePrewarmTopKHits);
        var stamp = jp1.Stamps.Single(s => s.PrimitiveId == "5.7c6e");
        Assert.Equal("cache-prewarmed", stamp.Verdict);
    }

    [Fact]
    public void Singleton_clusters_get_singleton_clusterer_verdict()
    {
        var cands = TwoClusterCands().ToList();
        var plan = ClusterAwareBudgetPlanner.Plan(cands, EmptyReport(),
            new ClusterAwareBudgetPolicy(BudgetMs: 4L * 60L * 60L * 1000L));
        var inner = ClusterInformedPrewarmPredictor.Predict(plan, cands, Array.Empty<IngredientUsageEntry>(), Now);
        var gate = GateAwareClusterPriorityProjector.Project(plan, AllAutoApprove(plan));
        var hotLane = TemporalHotLaneProjector.Project(gate, plan, ImminentDeadlines(plan), Now);
        var prewarm = GateAwarePrewarmProjector.Project(inner, hotLane, plan);

        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm,
            new PlanProvenancePolicy(IncludeRejectedJobs: true));

        var lonely = r.JobProvenances.SingleOrDefault(jp => jp.JobId == J(5));
        if (lonely != null)
        {
            // J(5) has lonely ingredient → singleton (negative ClusterId).
            Assert.True(lonely.ClusterId < 0);
            var clustererStamp = lonely.Stamps.Single(s => s.PrimitiveId == "5.5");
            Assert.Equal("singleton", clustererStamp.Verdict);
        }
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);
        Assert.Same(PlanProvenancePolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_reference_equal()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var custom = new PlanProvenancePolicy(CachePrewarmTopK: 5, IncludeRejectedJobs: true);
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Total_stamps_equals_sum_of_per_job_stamps()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        Assert.Equal(r.JobProvenances.Sum(jp => jp.Stamps.Count), r.TotalStampsEmitted);
    }

    [Fact]
    public void Distinct_primitives_observed_includes_5_5_and_above()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        Assert.True(r.DistinctPrimitivesObserved >= 5,
            $"expected at least 5 primitive ids; got {r.DistinctPrimitivesObserved}");
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);
        Assert.Contains("VL.cog.provenance", r.Reason);
        Assert.Contains("jobs=", r.Reason);
        Assert.Contains("stamps=", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var a = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);
        var b = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        Assert.Equal(a.JobsWithProvenance, b.JobsWithProvenance);
        Assert.Equal(a.TotalStampsEmitted, b.TotalStampsEmitted);
        Assert.Equal(a.JobProvenances.Select(jp => jp.JobId),
                     b.JobProvenances.Select(jp => jp.JobId));
    }

    [Fact]
    public void Job_provenances_sorted_by_job_id_for_determinism()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = PlanProvenanceProjector.Project(plan, gate, hotLane, prewarm);

        var sorted = r.JobProvenances.Select(jp => jp.JobId).OrderBy(id => id).ToList();
        Assert.Equal(sorted, r.JobProvenances.Select(jp => jp.JobId).ToList());
    }
}
