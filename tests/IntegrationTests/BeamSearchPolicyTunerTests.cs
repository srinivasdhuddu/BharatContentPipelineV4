using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BeamSearchPolicyTunerTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
    private static Guid J(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");
    private static ClusterAwareJobCandidate Cand(int idx, long ms, double prio, IEnumerable<string> ing,
        UserRenderIntent intent = UserRenderIntent.MythologicalEpic, RenderMode mode = RenderMode.Parallax2_5D)
        => new(J(idx), ms, prio, "render", intent, mode, new HashSet<string>(ing, StringComparer.Ordinal));
    private static BottleneckReport EmptyBottleneck() => BottleneckReport.Empty(Now.AddHours(-1), Now, "no data");
    private static List<ClusterAwareJobCandidate> Cands() => new()
    {
        Cand(1, 60_000, 0.5, new[] { "a", "b", "c" }),
        Cand(2, 60_000, 0.5, new[] { "a", "b", "c" }),
        Cand(3, 90_000, 0.4, new[] { "x", "y", "z" }, UserRenderIntent.NewsExplainer, RenderMode.Slideshow),
    };
    private static PolicyMutationRecommendation Rec(string knob, double mult)
        => new(knob, MutationDirection.Increase, mult, RecommendationUrgency.Urgent, "r", "axis", 1);

    [Fact]
    public void Null_inputs_throw()
    {
        var bn = EmptyBottleneck(); var p = new ClusterAwareBudgetPolicy();
        var recs = Array.Empty<PolicyMutationRecommendation>();
        Assert.Throws<ArgumentNullException>(() => BeamSearchPolicyTuner.Search(null!, bn, p, recs));
        Assert.Throws<ArgumentNullException>(() => BeamSearchPolicyTuner.Search(Cands(), null!, p, recs));
        Assert.Throws<ArgumentNullException>(() => BeamSearchPolicyTuner.Search(Cands(), bn, null!, recs));
        Assert.Throws<ArgumentNullException>(() => BeamSearchPolicyTuner.Search(Cands(), bn, p, null!));
    }

    [Fact]
    public void Policy_validates_subset_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BeamSearchPolicy(MaxSubsetSize: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BeamSearchPolicy(MaxSubsetSize: 5));
    }

    [Fact]
    public void Empty_recommendations_yields_no_candidates()
    {
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(),
            Array.Empty<PolicyMutationRecommendation>());
        Assert.Equal(0, r.CandidatesEvaluated);
        Assert.Null(r.BestCandidate);
        Assert.Empty(r.RankedCandidates);
    }

    [Fact]
    public void Evaluates_all_subsets_up_to_max_size()
    {
        // 3 recs, max k=2 → C(3,1)+C(3,2) = 3+3 = 6 candidates.
        var recs = new[] { Rec("BudgetMs", 1.1), Rec("PadCoefficient", 0.9), Rec("JaccardThreshold", 1.05) };
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(),
            recs, null, new BeamSearchPolicy(MaxSubsetSize: 2));
        Assert.Equal(6, r.CandidatesEvaluated);
    }

    [Fact]
    public void MaxResultsReported_caps_ranked_list()
    {
        var recs = new[] { Rec("BudgetMs", 1.1), Rec("PadCoefficient", 0.9), Rec("JaccardThreshold", 1.05) };
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(),
            recs, null, new BeamSearchPolicy(MaxSubsetSize: 2, MaxResultsReported: 2));
        Assert.True(r.RankedCandidates.Count <= 2);
    }

    [Fact]
    public void Best_candidate_has_highest_score()
    {
        var recs = new[] { Rec("BudgetMs", 1.5), Rec("PadCoefficient", 0.95) };
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(),
            new ClusterAwareBudgetPolicy(BudgetMs: 100_000), recs, null);
        Assert.NotNull(r.BestCandidate);
        Assert.True(r.RankedCandidates.All(c => c.Score <= r.BestCandidate!.Score));
    }

    [Fact]
    public void AppliedPolicy_default_reference_equal()
    {
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(),
            Array.Empty<PolicyMutationRecommendation>());
        Assert.Same(BeamSearchPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(),
            new[] { Rec("BudgetMs", 1.1) });
        Assert.Contains("VL.cog.search", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var recs = new[] { Rec("BudgetMs", 1.1), Rec("PadCoefficient", 0.9) };
        var a = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(), recs);
        var b = BeamSearchPolicyTuner.Search(Cands(), EmptyBottleneck(), new ClusterAwareBudgetPolicy(), recs);
        Assert.Equal(a.CandidatesEvaluated, b.CandidatesEvaluated);
        Assert.Equal(a.BestCandidate?.Score, b.BestCandidate?.Score);
    }
}
