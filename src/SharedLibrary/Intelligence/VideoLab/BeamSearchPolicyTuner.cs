// ============================================================================
// BeamSearchPolicyTuner — Innovation 5.8k
// ============================================================================
// TWENTY-FIRST FUSION. The SEARCH axis. Given N recommendations, exhaustively
// evaluates every k-subset (k=1..MaxSubsetSize) by composing 5.8h
// RolloutSimulator + a synthetic health proxy, and picks the subset with the
// best score-improvement-per-magnitude.
//
// Health proxy here is a LIGHTWEIGHT scalar: NewlySelectedJobCount minus
// NewlyRejectedJobCount, divided by 1 + |TotalCostDeltaMs|. We use a proxy
// (not 5.8e) because 5.8e needs a fresh CoherenceReport for the mutated
// world, which would require the operator to re-run audits. The tuner's job
// is comparative ranking, not absolute scoring.
//
// Bounded search: MaxSubsetSize defaults to 3, capped at 4 to keep the
// number of evaluations small (sum_{k=1..4} C(N,k)).
//
// Pure: no clock, no I/O.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TunerCandidate(
    IReadOnlyList<int> RecommendationIndices,
    int NewlySelectedJobCount,
    int NewlyRejectedJobCount,
    long BudgetDeltaMs,
    long TotalCostDeltaMs,
    double Score);

public sealed record BeamSearchPolicy(
    int MaxSubsetSize = 3,
    int MaxResultsReported = 10)
{
    public static BeamSearchPolicy Default { get; } = new();

    public int MaxSubsetSize { get; init; } = MaxSubsetSize is >= 1 and <= 4
        ? MaxSubsetSize
        : throw new ArgumentOutOfRangeException(nameof(MaxSubsetSize));

    public int MaxResultsReported { get; init; } = MaxResultsReported >= 1
        ? MaxResultsReported
        : throw new ArgumentOutOfRangeException(nameof(MaxResultsReported));
}

public sealed record BeamSearchTunerReport(
    TunerCandidate? BestCandidate,
    IReadOnlyList<TunerCandidate> RankedCandidates,
    int CandidatesEvaluated,
    string Reason,
    BeamSearchPolicy AppliedPolicy);

public static class BeamSearchPolicyTuner
{
    private const string Ns = "VL.cog.search";

    public static BeamSearchTunerReport Search(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        ClusterAwareBudgetPolicy basePolicy,
        IReadOnlyList<PolicyMutationRecommendation> recommendations,
        PolicyMutationApplyPolicy? applyPolicy = null,
        BeamSearchPolicy? policy = null)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (bottleneckReport is null) throw new ArgumentNullException(nameof(bottleneckReport));
        if (basePolicy is null) throw new ArgumentNullException(nameof(basePolicy));
        if (recommendations is null) throw new ArgumentNullException(nameof(recommendations));
        policy ??= BeamSearchPolicy.Default;

        var candList = candidates.ToList();
        var recList = recommendations.Where(r => r is not null).ToList();

        var evaluated = new List<TunerCandidate>();
        var n = recList.Count;
        var maxK = Math.Min(policy.MaxSubsetSize, n);

        for (int k = 1; k <= maxK; k++)
        {
            foreach (var subset in Combinations(n, k))
            {
                var subsetRecs = subset.Select(i => recList[i]).ToList();
                var sim = RolloutSimulator.Simulate(
                    candList, bottleneckReport, basePolicy, subsetRecs, applyPolicy);

                var score = ScoreOf(sim);
                evaluated.Add(new TunerCandidate(
                    RecommendationIndices: subset.ToList(),
                    NewlySelectedJobCount: sim.NewlySelectedJobCount,
                    NewlyRejectedJobCount: sim.NewlyRejectedJobCount,
                    BudgetDeltaMs:         sim.BudgetDeltaMs,
                    TotalCostDeltaMs:      sim.TotalCostDeltaMs,
                    Score:                 score));
            }
        }

        var ranked = evaluated
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.RecommendationIndices.Count)
            .Take(policy.MaxResultsReported)
            .ToList();

        var best = ranked.Count > 0 ? ranked[0] : null;
        var reason = $"{Ns}: evaluated={evaluated.Count} reported={ranked.Count} bestScore={(best?.Score ?? 0):F4}";

        return new BeamSearchTunerReport(
            BestCandidate:        best,
            RankedCandidates:     ranked,
            CandidatesEvaluated:  evaluated.Count,
            Reason:               reason,
            AppliedPolicy:        policy);
    }

    private static double ScoreOf(RolloutSimulationReport sim)
    {
        // (jobs gained - jobs lost) penalised by total cost spike magnitude.
        var gained = sim.NewlySelectedJobCount - sim.NewlyRejectedJobCount;
        var costMag = 1.0 + Math.Abs(sim.TotalCostDeltaMs);
        return gained / costMag;
    }

    private static IEnumerable<int[]> Combinations(int n, int k)
    {
        if (k <= 0 || k > n) yield break;
        var idx = new int[k];
        for (int i = 0; i < k; i++) idx[i] = i;
        while (true)
        {
            yield return (int[])idx.Clone();
            int p = k - 1;
            while (p >= 0 && idx[p] == n - k + p) p--;
            if (p < 0) yield break;
            idx[p]++;
            for (int i = p + 1; i < k; i++) idx[i] = idx[i - 1] + 1;
        }
    }
}
