// VL.cog.adaptive.weights.cohort — Innovation 5.1e:
// context-cohort pooling. The missing tier between (op,intent,mode)
// and (op,*,*).
//
// 5.1d's three-tier hierarchy:
//   T1: (operator, intent, mode)     — most specific
//   T2: (operator)                   — operator's average across contexts
//   T3: global                       — community across everything
//
// But there's a strictly-more-relevant pool than T2 sometimes:
//
//   "Forget Alice's average — what does THE COMMUNITY think about
//    MythologicalEpic+Parallax2_5D specifically?"
//
// That's a slice-pool: all outcomes from any operator on a given
// (Intent, Mode) — which is more context-relevant than T2 (operator
// average across all contexts) and more operator-relevant than T3
// (global average across everything). It's the missing middle.
//
// 5.1e inserts it as a new tier and re-numbers:
//
//   T1: (op, intent, mode)            — 5.1d tier 1
//   T2: (intent, mode) cohort         — NEW
//   T3: (op)                          — 5.1d tier 2
//   T4: global                        — 5.1d tier 3
//   T5: initial defaults              — 5.1d tier 4
//
// Locked properties:
//
//   1. PURE — same outcomes + clock + policy → same maps + tiers.
//   2. ZERO new math — wraps 5.1d for T1+T3+T4+T5 and runs 5.1b
//      directly over each (intent, mode) slice for T2.
//   3. OPERATOR-AGNOSTIC cohort — slice pool ignores OperatorId so a
//      brand-new operator with zero history STILL benefits from the
//      community's slice-specific opinion.
//   4. SAFETY VALVE inherited at every tier (5.1b's MinOutcomesPerKind).
//   5. Snoozed neutrality, staleness window, calibration formula —
//      inherited.
//   6. ContextSlice is a value-type record struct.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The (Intent, Mode) projection of a <see cref="ContextKey"/> — the cohort axis.</summary>
public readonly record struct ContextSlice(
    UserRenderIntent Intent,
    RenderMode Mode);

/// <summary>Five-tier hierarchical result wrapping 5.1d.</summary>
public sealed record ContextCohortWeightResult(
    /// <summary>Full 5.1d result — provides T1, T3, T4, T5.</summary>
    ContextualWeightResult Contextual,
    /// <summary>NEW T2 — calibration per <c>(intent, mode)</c> pooled across ALL operators.</summary>
    IReadOnlyDictionary<ContextSlice, AdaptiveWeightResult> ByContextSlice,
    /// <summary>Number of slices whose calibration learned.</summary>
    int CohortSlicesLearned,
    /// <summary>Number of slices whose calibration fell through.</summary>
    int CohortSlicesFallenBack,
    /// <summary>Total outcomes considered (pass-through from inner contextual result).</summary>
    int TotalOutcomesConsidered);

/// <summary>Pure five-tier hierarchical learner.</summary>
public static class ContextCohortAdaptiveWeightLearner
{
    public static ContextCohortWeightResult Learn(
        IEnumerable<ContextualActionOutcome> outcomes,
        DateTimeOffset nowUtc,
        AdaptiveWeightPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        var p = policy ?? new AdaptiveWeightPolicy();
        var all = outcomes.Where(o => o is not null).ToList();

        // T1 + T3 + T4 + T5 in one shot — 5.1d nests 5.1c which nests 5.1b.
        var contextual = ContextualAdaptiveWeightLearner.Learn(all, nowUtc, p);

        // T2 NEW — slice-pooled across operators.
        var byContextSlice = new Dictionary<ContextSlice, AdaptiveWeightResult>();
        var cohortLearned = 0;
        var cohortFell = 0;
        foreach (var grp in all.GroupBy(o => new ContextSlice(o.Intent, o.Mode)))
        {
            var sliceResult = AdaptiveWeightLearner.Learn(
                grp.Select(o => o.ToPooledOutcome()),
                nowUtc,
                p);
            byContextSlice[grp.Key] = sliceResult;
            if (sliceResult.Learned) cohortLearned++;
            else cohortFell++;
        }

        return new ContextCohortWeightResult(
            Contextual:              contextual,
            ByContextSlice:          byContextSlice,
            CohortSlicesLearned:     cohortLearned,
            CohortSlicesFallenBack:  cohortFell,
            TotalOutcomesConsidered: contextual.TotalOutcomesConsidered);
    }

    /// <summary>
    /// Resolve weights through the five-tier hierarchy. Returns the FIRST tier
    /// whose calibration produced <c>Learned=true</c>.
    /// </summary>
    public static ImpactWeights WeightsFor(
        ContextCohortWeightResult result,
        string operatorId,
        UserRenderIntent intent,
        RenderMode mode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));

        var op = operatorId.Trim();
        var ctxKey = new ContextKey(op, intent, mode);
        var sliceKey = new ContextSlice(intent, mode);
        var inner = result.Contextual;

        // T1 — (op, intent, mode)
        if (inner.ByContext.TryGetValue(ctxKey, out var t1) && t1.Learned)
            return t1.Weights;

        // T2 — cohort (intent, mode) pooled across all operators
        if (result.ByContextSlice.TryGetValue(sliceKey, out var t2) && t2.Learned)
            return t2.Weights;

        // T3 — (op) operator pool
        if (inner.PerOperatorFallback.ByOperator.TryGetValue(op, out var t3) && t3.Learned)
            return t3.Weights;

        // T4/T5 — global (or initial pass-through if global also under-sampled)
        return inner.PerOperatorFallback.GlobalFallback.Weights;
    }

    /// <summary>Diagnostic helper — report which tier <c>WeightsFor</c> would resolve to (1..5).</summary>
    public static int ResolvedTier(
        ContextCohortWeightResult result,
        string operatorId,
        UserRenderIntent intent,
        RenderMode mode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));

        var op = operatorId.Trim();
        var ctxKey = new ContextKey(op, intent, mode);
        var sliceKey = new ContextSlice(intent, mode);
        var inner = result.Contextual;

        if (inner.ByContext.TryGetValue(ctxKey, out var t1) && t1.Learned) return 1;
        if (result.ByContextSlice.TryGetValue(sliceKey, out var t2) && t2.Learned) return 2;
        if (inner.PerOperatorFallback.ByOperator.TryGetValue(op, out var t3) && t3.Learned) return 3;
        if (inner.PerOperatorFallback.GlobalFallback.Learned) return 4;
        return 5;
    }
}
