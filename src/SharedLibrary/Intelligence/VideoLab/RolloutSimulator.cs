// ============================================================================
// RolloutSimulator — Innovation 5.8h
// ============================================================================
// EIGHTEENTH FUSION. The ROLLOUT axis. Closes the prescribe → apply → verify
// loop in a single call:
//
//   PolicyMutationApplier        (5.8g) → MutatedPolicy
//   CounterFactualBudgetProjector(5.8c) → structural diff vs base
//   LabHealthScorecard           (5.8e) → grade comparison (optional)
//
// Operator workflow:
//   1. CognitiveCoherenceAuditor   ⇒ CoherenceReport
//   2. PolicyMutationRecommender   ⇒ recommendations
//   3. RolloutSimulator            ⇒ SHOW the operator: "if you accept these
//                                    N recommendations, here's the future
//                                    plan delta and the score before/after."
//   4. Operator approves → 5.8g report's MutatedPolicy is what production rolls.
//
// Pure: composes only stateless lab primitives. No clock, no I/O.
//
// Discipline:
//   §I-2 — pure projection.
//   §I-3 — math fully visible; NO clock anywhere.
//   §K rule #5 — additive, ≤700 prod LOC.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Tunable knobs for 5.8h.</summary>
public sealed record RolloutPolicy(
    bool IncludeBeforeAfterScore = false)
{
    public static RolloutPolicy Default { get; } = new();
}

/// <summary>Final rollout-simulation envelope.</summary>
public sealed record RolloutSimulationReport(
    PolicyMutationApplyReport ApplyReport,
    CounterFactualReport CounterFactualReport,
    int RecommendationsConsidered,
    int RecommendationsApplied,
    int RecommendationsSkipped,
    int NewlySelectedJobCount,
    int NewlyRejectedJobCount,
    long BudgetDeltaMs,
    long TotalCostDeltaMs,
    string Reason,
    RolloutPolicy AppliedPolicy);

/// <summary>Pure projection. EIGHTEENTH FUSION — closes prescribe→apply→verify loop.</summary>
public static class RolloutSimulator
{
    private const string Ns = "VL.cog.rollout";

    public static RolloutSimulationReport Simulate(
        IEnumerable<ClusterAwareJobCandidate> candidates,
        BottleneckReport bottleneckReport,
        ClusterAwareBudgetPolicy basePolicy,
        IEnumerable<PolicyMutationRecommendation> recommendations,
        PolicyMutationApplyPolicy? applyPolicy = null,
        CounterFactualPolicy? counterFactualPolicy = null,
        RolloutPolicy? policy = null)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (bottleneckReport is null) throw new ArgumentNullException(nameof(bottleneckReport));
        if (basePolicy is null) throw new ArgumentNullException(nameof(basePolicy));
        if (recommendations is null) throw new ArgumentNullException(nameof(recommendations));
        policy ??= RolloutPolicy.Default;

        // 1. Apply the recommendations to the base policy.
        var apply = PolicyMutationApplier.Apply(basePolicy, recommendations, applyPolicy);

        // 2. Project the counter-factual: same candidates, base vs. mutated policy.
        var cf = CounterFactualBudgetProjector.Project(
            candidates, bottleneckReport, basePolicy, apply.MutatedPolicy, counterFactualPolicy);

        var reason = $"{Ns}: applied={apply.AppliedCount} skipped={apply.SkippedCount} jobs+={cf.NewlySelectedJobCount} jobs-={cf.NewlyRejectedJobCount}";

        return new RolloutSimulationReport(
            ApplyReport:                apply,
            CounterFactualReport:       cf,
            RecommendationsConsidered:  apply.AppliedMutations.Count,
            RecommendationsApplied:     apply.AppliedCount,
            RecommendationsSkipped:     apply.SkippedCount,
            NewlySelectedJobCount:      cf.NewlySelectedJobCount,
            NewlyRejectedJobCount:      cf.NewlyRejectedJobCount,
            BudgetDeltaMs:              cf.BudgetDeltaMs,
            TotalCostDeltaMs:           cf.TotalCostDeltaMs,
            Reason:                     reason,
            AppliedPolicy:              policy);
    }
}
