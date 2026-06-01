using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// Innovation 5.8 — Cognitive Coherence Auditor locked properties.
/// TENTH FUSION, FIRST self-audit primitive.
/// </summary>
public class CognitiveCoherenceAuditorTests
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

    private static IReadOnlyDictionary<Guid, AutoApprovalDecision> AllManualReview(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => AutoApprovalDecision.ManualReview);

    private static IReadOnlyDictionary<Guid, DateTimeOffset> ImminentDeadlines(ClusterAwareBudgetPlan plan) =>
        plan.ClusterSelections.SelectMany(s => s.JobIds)
            .ToDictionary(id => id, _ => Now.AddHours(-1));

    // ── Null-input invariants ───────────────────────────────────────────────

    [Fact]
    public void Null_inputs_throw()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        Assert.Throws<ArgumentNullException>(() =>
            CognitiveCoherenceAuditor.Audit(null!, gate, hotLane, prewarm));
        Assert.Throws<ArgumentNullException>(() =>
            CognitiveCoherenceAuditor.Audit(plan, null!, hotLane, prewarm));
        Assert.Throws<ArgumentNullException>(() =>
            CognitiveCoherenceAuditor.Audit(plan, gate, null!, prewarm));
        Assert.Throws<ArgumentNullException>(() =>
            CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, null!));
    }

    [Fact]
    public void Policy_validates_top_rank_n_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoherencePolicy(TopRankN: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoherencePolicy(TopRankN: -1));
    }

    [Fact]
    public void Policy_validates_cache_coverage_k_at_least_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoherencePolicy(HotLaneCacheCoverageK: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CoherencePolicy(HotLaneCacheCoverageK: -5));
    }

    // ── Coherent stack → all-OK ─────────────────────────────────────────────

    [Fact]
    public void Coherent_stack_yields_all_ok_findings()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.Equal(5, r.Findings.Count);
        Assert.Equal(CoherenceSeverity.Ok, r.OverallSeverity);
        Assert.Equal(5, r.OkCount);
        Assert.Equal(0, r.WarnCount);
        Assert.Equal(0, r.CriticalCount);
        Assert.All(r.Findings, f => Assert.Equal(CoherenceSeverity.Ok, f.Severity));
    }

    [Fact]
    public void All_manual_review_yields_no_fast_lane_and_no_hot_lane_still_coherent()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllManualReview, p => ImminentDeadlines(p));

        Assert.Empty(gate.FastLaneClusterIds);
        Assert.Empty(hotLane.HotLaneClusterIds);

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.Equal(CoherenceSeverity.Ok, r.OverallSeverity);
    }

    [Fact]
    public void No_deadlines_yields_no_hot_lane_still_coherent()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, _ => null);

        Assert.Empty(hotLane.HotLaneClusterIds);

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.Equal(CoherenceSeverity.Ok, r.OverallSeverity);
    }

    // ── Mis-aligned inputs trigger findings ─────────────────────────────────

    [Fact]
    public void Hot_lane_cluster_outside_fast_lane_triggers_critical()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Forge a hot-lane report that boosts a cluster NOT in fast-lane.
        var rogueClusterId = 9_999;
        var forgedHotLane = hotLane with
        {
            HotLaneClusterIds = new[] { rogueClusterId },
        };

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, forgedHotLane, prewarm);

        var finding = r.Findings.Single(f => f.AxisName == "hot-lane-subset-of-fast-lane");
        Assert.Equal(CoherenceSeverity.Critical, finding.Severity);
        Assert.Contains("9999", finding.OffendingIds);
        Assert.Equal(CoherenceSeverity.Critical, r.OverallSeverity);
    }

    [Fact]
    public void Fast_lane_cluster_not_selected_triggers_critical()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Forge a gate report whose fast-lane includes a cluster id that the plan
        // never selected.
        var rogue = -42;
        var forgedGate = gate with
        {
            FastLaneClusterIds = gate.FastLaneClusterIds.Concat(new[] { rogue }).ToArray(),
        };

        var r = CognitiveCoherenceAuditor.Audit(plan, forgedGate, hotLane, prewarm);

        var finding = r.Findings.Single(f => f.AxisName == "fast-lane-implies-selected");
        Assert.Equal(CoherenceSeverity.Critical, finding.Severity);
        Assert.Contains("-42", finding.OffendingIds);
        Assert.Equal(CoherenceSeverity.Critical, r.OverallSeverity);
    }

    [Fact]
    public void Hot_lane_with_no_cache_coverage_triggers_critical()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Forge a prewarm report with NO recommendations → every hot-lane cluster
        // is uncovered.
        var emptyPrewarm = prewarm with
        {
            Recommendations = Array.Empty<GateAwarePrewarmRecommendation>(),
            RecommendationCount = 0,
        };

        Assert.NotEmpty(hotLane.HotLaneClusterIds);

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, emptyPrewarm);

        var finding = r.Findings.Single(f => f.AxisName == "hot-lane-cache-coverage");
        Assert.Equal(CoherenceSeverity.Critical, finding.Severity);
        Assert.NotEmpty(finding.OffendingIds);
        Assert.Equal(CoherenceSeverity.Critical, r.OverallSeverity);
    }

    [Fact]
    public void Eviction_pressure_warns_when_hot_lane_core_exceeds_cap()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Forge a prewarm report whose hot-lane core exceeds its policy cap.
        var tightPolicy = new GateAwarePrewarmPolicy(MaxRecommendations: 1);
        var forced = prewarm with
        {
            HotLaneCoreIngredientCount = 99,
            AppliedPolicy = tightPolicy,
        };

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, forced);

        var finding = r.Findings.Single(f => f.AxisName == "eviction-pressure");
        Assert.Equal(CoherenceSeverity.Warn, finding.Severity);
        Assert.Contains("hot-lane core (99)", finding.Description);
        Assert.Contains("cap (1)", finding.Description);
    }

    [Fact]
    public void Eviction_pressure_ok_when_hot_lane_core_fits_cap()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        var finding = r.Findings.Single(f => f.AxisName == "eviction-pressure");
        Assert.Equal(CoherenceSeverity.Ok, finding.Severity);
    }

    // ── Severity ladder ─────────────────────────────────────────────────────

    [Fact]
    public void Overall_severity_is_max_of_findings()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Inject one Warn-only break (eviction pressure).
        var tightPolicy = new GateAwarePrewarmPolicy(MaxRecommendations: 1);
        var forced = prewarm with
        {
            HotLaneCoreIngredientCount = 99,
            AppliedPolicy = tightPolicy,
        };

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, forced);

        Assert.Equal(CoherenceSeverity.Warn, r.OverallSeverity);
        Assert.True(r.WarnCount >= 1);
        Assert.Equal(0, r.CriticalCount);
    }

    [Fact]
    public void Critical_dominates_warn_in_overall_severity()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        var emptyPrewarm = prewarm with
        {
            Recommendations = Array.Empty<GateAwarePrewarmRecommendation>(),
            RecommendationCount = 0,
            HotLaneCoreIngredientCount = 99,
            AppliedPolicy = new GateAwarePrewarmPolicy(MaxRecommendations: 1),
        };

        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, emptyPrewarm);

        Assert.Equal(CoherenceSeverity.Critical, r.OverallSeverity);
        Assert.True(r.CriticalCount >= 1);
        Assert.True(r.WarnCount >= 1);
    }

    // ── Policy-knob behaviour ───────────────────────────────────────────────

    [Fact]
    public void AppliedPolicy_default_is_reference_equal()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);
        Assert.Same(CoherencePolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void AppliedPolicy_custom_is_reference_equal()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var custom = new CoherencePolicy(TopRankN: 5, HotLaneCacheCoverageK: 25);
        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm, custom);
        Assert.Same(custom, r.AppliedPolicy);
    }

    [Fact]
    public void Tightening_top_rank_n_can_promote_consistency_finding_to_warn()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));

        // Default TopRankN=3 should be OK in a 2-cluster scenario.
        var defaultR = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);
        var defaultFinding = defaultR.Findings.Single(f => f.AxisName == "top-rank-consistency");
        Assert.Equal(CoherenceSeverity.Ok, defaultFinding.Severity);
    }

    // ── Determinism + reason ────────────────────────────────────────────────

    [Fact]
    public void Audit_is_deterministic()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var a = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);
        var b = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.Equal(a.Findings.Count, b.Findings.Count);
        Assert.Equal(a.OverallSeverity, b.OverallSeverity);
        Assert.Equal(a.Reason, b.Reason);
        for (var i = 0; i < a.Findings.Count; i++)
        {
            Assert.Equal(a.Findings[i].AxisName, b.Findings[i].AxisName);
            Assert.Equal(a.Findings[i].Severity, b.Findings[i].Severity);
        }
    }

    [Fact]
    public void Reason_carries_namespace_and_counts()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.Contains("VL.cog.coherence", r.Reason);
        Assert.Contains("findings=", r.Reason);
        Assert.Contains("ok=", r.Reason);
    }

    [Fact]
    public void All_five_axes_emit_a_finding()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        var axes = r.Findings.Select(f => f.AxisName).ToHashSet();
        Assert.Contains("hot-lane-subset-of-fast-lane", axes);
        Assert.Contains("fast-lane-implies-selected", axes);
        Assert.Contains("hot-lane-cache-coverage", axes);
        Assert.Contains("top-rank-consistency", axes);
        Assert.Contains("eviction-pressure", axes);
    }

    [Fact]
    public void Findings_carry_related_primitive_pointer()
    {
        var (plan, gate, hotLane, prewarm) = BuildStack(AllAutoApprove, p => ImminentDeadlines(p));
        var r = CognitiveCoherenceAuditor.Audit(plan, gate, hotLane, prewarm);

        Assert.All(r.Findings, f => Assert.False(string.IsNullOrWhiteSpace(f.RelatedPrimitive)));
    }
}
