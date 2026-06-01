// ============================================================================
// CounterFactualBudgetProjector — Innovation 5.8c
// ============================================================================
// THIRTEENTH FUSION. The COUNTER-FACTUAL AXIS — given a baseline 5.5d plan
// and a mutated policy, re-run 5.5d with the mutation and emit the delta.
// "If I bump my budget by 20%, what changes?" answered without touching
// production state.
//
// Pure projection: re-uses ClusterAwareBudgetPlanner.Plan as a primitive.
// Not a recomputation OF the projection - it IS a projection of the lab's
// own deterministic planner under a different knob, then a structural diff.
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One job's selection delta between baseline and mutated plan.</summary>
public sealed record CounterFactualJobDelta(
    Guid JobId,
    bool BaselineSelected,
    bool MutatedSelected,
    string Transition);   // "stayed-in", "stayed-out", "newly-selected", "newly-rejected"

/// <summary>One cluster's selection delta.</summary>
public sealed record CounterFactualClusterDelta(
    int ClusterId,
    bool BaselineSelected,
    bool MutatedSelected,
    long BaselineEffectiveCostMs,
    long MutatedEffectiveCostMs,
    long EffectiveCostDeltaMs);

/// <summary>Tunable knobs for 5.8c.</summary>
public sealed record CounterFactualPolicy(int MaxJobDeltasReported = 200)
{
    public static CounterFactualPolicy Default { get; } = new();

    public int MaxJobDeltasReported { get; init; } = MaxJobDeltasReported >= 1
        ? MaxJobDeltasReported
        : throw new ArgumentOutOfRangeException(nameof(MaxJobDeltasReported));
}

/// <summary>Final envelope.</summary>
public sealed record CounterFactualReport(
    ClusterAwareBudgetPlan BaselinePlan,
    ClusterAwareBudgetPlan MutatedPlan,
    int NewlySelectedJobCount,
    int NewlyRejectedJobCount,
    int NewlySelectedClusterCount,
    int NewlyRejectedClusterCount,
    long BudgetDeltaMs,
    long TotalCostDeltaMs,
    long TotalSavingsDeltaMs,
    IReadOnlyList<CounterFactualJobDelta> JobDeltas,
    IReadOnlyList<CounterFactualClusterDelta> ClusterDeltas,
    string Reason,
    CounterFactualPolicy AppliedPolicy);

/// <summary>Pure projection. THIRTEENTH FUSION — counter-factual axis.</summary>
public static class CounterFactualBudgetProjector
{
    private const string Ns = "VL.cog.counterfactual";

    public static CounterFactualReport Project(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        ClusterAwareBudgetPolicy basePolicy,
        ClusterAwareBudgetPolicy mutatedPolicy,
        CounterFactualPolicy? policy = null)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (bottleneckReport is null) throw new ArgumentNullException(nameof(bottleneckReport));
        if (basePolicy is null) throw new ArgumentNullException(nameof(basePolicy));
        if (mutatedPolicy is null) throw new ArgumentNullException(nameof(mutatedPolicy));
        policy ??= CounterFactualPolicy.Default;

        var candList = candidates.Where(c => c is not null).ToList();

        var baselinePlan = ClusterAwareBudgetPlanner.Plan(candList, bottleneckReport, basePolicy);
        var mutatedPlan = ClusterAwareBudgetPlanner.Plan(candList, bottleneckReport, mutatedPolicy);

        var baselineSelectedJobs = baselinePlan.SelectedJobIds?.ToHashSet() ?? new HashSet<Guid>();
        var mutatedSelectedJobs = mutatedPlan.SelectedJobIds?.ToHashSet() ?? new HashSet<Guid>();

        var allJobIds = candList.Select(c => c.JobId).Distinct().OrderBy(id => id).ToList();
        var jobDeltas = new List<CounterFactualJobDelta>(capacity: allJobIds.Count);
        int newlySelectedJobs = 0, newlyRejectedJobs = 0;

        foreach (var jid in allJobIds)
        {
            var b = baselineSelectedJobs.Contains(jid);
            var m = mutatedSelectedJobs.Contains(jid);
            string transition = (b, m) switch
            {
                (true, true) => "stayed-in",
                (false, false) => "stayed-out",
                (false, true) => "newly-selected",
                (true, false) => "newly-rejected",
            };
            if (!b && m) newlySelectedJobs++;
            if (b && !m) newlyRejectedJobs++;
            jobDeltas.Add(new CounterFactualJobDelta(jid, b, m, transition));
        }

        // Cluster deltas join by ClusterId.
        var baselineClustersById = baselinePlan.ClusterSelections.ToDictionary(s => s.ClusterId);
        var mutatedClustersById = mutatedPlan.ClusterSelections.ToDictionary(s => s.ClusterId);
        var allClusterIds = baselineClustersById.Keys.Union(mutatedClustersById.Keys)
            .OrderBy(id => id).ToList();

        var clusterDeltas = new List<CounterFactualClusterDelta>(capacity: allClusterIds.Count);
        int newlySelectedClusters = 0, newlyRejectedClusters = 0;
        foreach (var cid in allClusterIds)
        {
            var bSel = baselineClustersById.TryGetValue(cid, out var b) && b.Selected;
            var mSel = mutatedClustersById.TryGetValue(cid, out var m) && m.Selected;
            var bCost = b?.EffectiveCostMs ?? 0;
            var mCost = m?.EffectiveCostMs ?? 0;
            if (!bSel && mSel) newlySelectedClusters++;
            if (bSel && !mSel) newlyRejectedClusters++;
            clusterDeltas.Add(new CounterFactualClusterDelta(
                ClusterId:                cid,
                BaselineSelected:         bSel,
                MutatedSelected:          mSel,
                BaselineEffectiveCostMs:  bCost,
                MutatedEffectiveCostMs:   mCost,
                EffectiveCostDeltaMs:     mCost - bCost));
        }

        var trimmedJobDeltas = jobDeltas.Take(policy.MaxJobDeltasReported).ToList();

        var reason = $"{Ns}: jobs+={newlySelectedJobs} jobs-={newlyRejectedJobs} clusters+={newlySelectedClusters} clusters-={newlyRejectedClusters}";

        return new CounterFactualReport(
            BaselinePlan:                baselinePlan,
            MutatedPlan:                 mutatedPlan,
            NewlySelectedJobCount:       newlySelectedJobs,
            NewlyRejectedJobCount:       newlyRejectedJobs,
            NewlySelectedClusterCount:   newlySelectedClusters,
            NewlyRejectedClusterCount:   newlyRejectedClusters,
            BudgetDeltaMs:               mutatedPolicy.BudgetMs - basePolicy.BudgetMs,
            TotalCostDeltaMs:            mutatedPlan.TotalEffectiveCostMs - baselinePlan.TotalEffectiveCostMs,
            TotalSavingsDeltaMs:         mutatedPlan.TotalAmortisedSavingsMs - baselinePlan.TotalAmortisedSavingsMs,
            JobDeltas:                   trimmedJobDeltas,
            ClusterDeltas:               clusterDeltas,
            Reason:                      reason,
            AppliedPolicy:               policy);
    }
}
