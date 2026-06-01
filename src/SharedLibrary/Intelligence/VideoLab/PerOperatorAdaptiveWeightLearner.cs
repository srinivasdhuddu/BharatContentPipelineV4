// VL.cog.adaptive.weights.peroperator — Innovation 5.1c:
// per-operator adaptive weight memory.
//
// 5.1b learns ONE global weight pair from a flat outcome stream.
// But operators have different tastes:
//   • Operator A approves 9/10 cluster compactions, dismisses upgrades.
//   • Operator B approves 8/10 media upgrades, dismisses clusters.
// A single global weight averages these into mush — neither operator
// gets a list tuned to their preferences.
//
// 5.1c partitions outcomes by OperatorId, runs the same calibration
// per partition, AND computes a global pooled fallback so brand-new
// operators (no history yet) still get a sensible bias on day one.
//
// Locked properties:
//
//   1. PURE — same outcomes + clock + policy → same per-operator map.
//   2. PARTITIONED — each operator's calibration is INDEPENDENT.
//      Operator A's history never bleeds into Operator B's weights.
//   3. GLOBAL FALLBACK — `GlobalFallback` is the result of pooling
//      ALL outcomes across operators through the same 5.1b learner.
//      `WeightsFor(unknownId)` returns the global fallback's weights;
//      `WeightsFor(knownId-but-not-yet-learned)` ALSO returns the
//      global fallback (per-operator pass-through is a stronger
//      signal than per-operator initial pass-through).
//   4. SAFETY VALVE inherited — each per-operator calibration runs
//      through 5.1b's own MinOutcomesPerKind gate; the global pool
//      runs the same gate over the union.
//   5. SNOOZED neutrality, staleness window, clamps, formula —
//      all inherited verbatim from 5.1b. Single source of truth.
//   6. OPERATOR ID — non-empty trimmed string. Case-sensitive
//      ("alice" ≠ "Alice"). Whitespace-only or null OperatorId on a
//      record throws at construction.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Operator-tagged variant of <see cref="ActionOutcome"/>.</summary>
public sealed record OperatorActionOutcome
{
    public string OperatorId { get; }
    public HighImpactActionKind Kind { get; }
    public ActionOutcomeDecision Decision { get; }
    public DateTimeOffset RecordedAtUtc { get; }

    public OperatorActionOutcome(
        string operatorId,
        HighImpactActionKind kind,
        ActionOutcomeDecision decision,
        DateTimeOffset recordedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));
        OperatorId = operatorId.Trim();
        Kind = kind;
        Decision = decision;
        RecordedAtUtc = recordedAtUtc;
    }

    /// <summary>Strip the operator tag for feeding into the underlying 5.1b learner.</summary>
    internal ActionOutcome ToPooledOutcome() => new(Kind, Decision, RecordedAtUtc);
}

/// <summary>Per-operator weight map plus a pooled global fallback.</summary>
public sealed record PerOperatorWeightResult(
    /// <summary>OperatorId → calibrated result. Always present per operator that contributed at least one outcome.</summary>
    IReadOnlyDictionary<string, AdaptiveWeightResult> ByOperator,
    /// <summary>Pooled-across-all-operators result — used as fallback for unknown or under-sampled operators.</summary>
    AdaptiveWeightResult GlobalFallback,
    /// <summary>Number of operators whose per-operator calibration successfully learned (Learned=true).</summary>
    int OperatorsLearned,
    /// <summary>Number of operators whose per-operator calibration fell through to pass-through (Learned=false).</summary>
    int OperatorsFallenBack,
    /// <summary>Total outcomes across all operators considered (post-staleness filter).</summary>
    int TotalOutcomesConsidered);

/// <summary>Pure per-operator extension over <see cref="AdaptiveWeightLearner"/>.</summary>
public static class PerOperatorAdaptiveWeightLearner
{
    public static PerOperatorWeightResult Learn(
        IEnumerable<OperatorActionOutcome> outcomes,
        DateTimeOffset nowUtc,
        AdaptiveWeightPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        var p = policy ?? new AdaptiveWeightPolicy();

        // Materialise once and drop nulls.
        var all = outcomes.Where(o => o is not null).ToList();

        // Pooled global fallback — single source of truth for unknown operators.
        var globalFallback = AdaptiveWeightLearner.Learn(
            all.Select(o => o.ToPooledOutcome()),
            nowUtc,
            p);

        // Group by operator (post-trim, case-sensitive).
        var byOperator = new SortedDictionary<string, AdaptiveWeightResult>(StringComparer.Ordinal);
        var learned = 0;
        var fellBack = 0;
        foreach (var grp in all.GroupBy(o => o.OperatorId, StringComparer.Ordinal)
                                .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var perOpResult = AdaptiveWeightLearner.Learn(
                grp.Select(o => o.ToPooledOutcome()),
                nowUtc,
                p);
            byOperator[grp.Key] = perOpResult;
            if (perOpResult.Learned) learned++;
            else fellBack++;
        }

        return new PerOperatorWeightResult(
            ByOperator:             byOperator,
            GlobalFallback:         globalFallback,
            OperatorsLearned:       learned,
            OperatorsFallenBack:    fellBack,
            TotalOutcomesConsidered: globalFallback.OutcomesConsidered);
    }

    /// <summary>
    /// Resolve weights for one operator. Returns the operator's calibrated weights when
    /// they have <c>Learned=true</c>; otherwise returns the global fallback's weights
    /// (whether the global itself learned or passed through).
    /// </summary>
    public static ImpactWeights WeightsFor(PerOperatorWeightResult result, string operatorId)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));
        var key = operatorId.Trim();
        if (result.ByOperator.TryGetValue(key, out var perOp) && perOp.Learned)
            return perOp.Weights;
        return result.GlobalFallback.Weights;
    }
}
