// VL.cog.adaptive.weights.contextual — Innovation 5.1d:
// contextual (operator × intent × mode) weight memory.
//
// 5.1c partitions outcomes by OperatorId — but Alice's instincts on
// `MythologicalEpic + Parallax2_5D` clusters are NOT the same as
// Alice's instincts on `NewsExplainer + Slideshow` clusters. Different
// content shape, different rhythm, different revealed preferences.
//
// 5.1d adds a finer partition `(OperatorId, Intent, Mode)` AND a
// THREE-TIER FALLBACK HIERARCHY so under-sampled contexts gracefully
// degrade through stronger and stronger pooling:
//
//     Tier 1: (Operator, Intent, Mode)   — most specific, may have <5 samples
//     Tier 2: (Operator)                 — 5.1c per-operator pool
//     Tier 3: (Global)                   — 5.1b global pool
//     Tier 4: (Initial defaults)         — pass-through
//
// `WeightsFor(result, op, intent, mode)` walks the tiers in order and
// returns the FIRST one whose calibration produced `Learned=true`.
// Initial defaults are reached only when EVERY tier passed through.
//
// Locked properties:
//
//   1. PURE — same outcomes + clock + policy → same maps + fallbacks.
//   2. PARTITIONED — context independence: alice/Mythological/2_5D's
//      history NEVER bleeds into alice/NewsExplainer/Slideshow's
//      weights. Verified by an opposite-preferences test.
//   3. NESTED FALLBACKS — tier 2 reuses 5.1c's full result (which
//      already contains 5.1b's global pool as its own fallback). No
//      new math, only partitioning + tier-resolution logic.
//   4. SAFETY VALVE inherited verbatim from 5.1b at every tier.
//   5. Snoozed neutrality, staleness, formula, clamps — inherited.
//   6. ContextKey is a value type — equality semantics for free.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The composite key for the finest partition: who+what+how.</summary>
public readonly record struct ContextKey(
    string OperatorId,
    UserRenderIntent Intent,
    RenderMode Mode);

/// <summary>Operator + job-context-tagged outcome row.</summary>
public sealed record ContextualActionOutcome
{
    public string OperatorId { get; }
    public UserRenderIntent Intent { get; }
    public RenderMode Mode { get; }
    public HighImpactActionKind Kind { get; }
    public ActionOutcomeDecision Decision { get; }
    public DateTimeOffset RecordedAtUtc { get; }

    public ContextualActionOutcome(
        string operatorId,
        UserRenderIntent intent,
        RenderMode mode,
        HighImpactActionKind kind,
        ActionOutcomeDecision decision,
        DateTimeOffset recordedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));
        OperatorId = operatorId.Trim();
        Intent = intent;
        Mode = mode;
        Kind = kind;
        Decision = decision;
        RecordedAtUtc = recordedAtUtc;
    }

    public ContextKey Context => new(OperatorId, Intent, Mode);

    /// <summary>Project to the bare per-operator outcome 5.1c consumes.</summary>
    internal OperatorActionOutcome ToOperatorOutcome() =>
        new(OperatorId, Kind, Decision, RecordedAtUtc);

    /// <summary>Project to the bare outcome 5.1b consumes (same projection 5.1c uses internally).</summary>
    internal ActionOutcome ToPooledOutcome() =>
        new(Kind, Decision, RecordedAtUtc);
}

/// <summary>Three-tier hierarchical result.</summary>
public sealed record ContextualWeightResult(
    /// <summary>Most-specific tier — calibration per <c>(operator, intent, mode)</c> bucket.</summary>
    IReadOnlyDictionary<ContextKey, AdaptiveWeightResult> ByContext,
    /// <summary>Tier-2 fallback — per-operator (which itself contains the tier-3 global fallback).</summary>
    PerOperatorWeightResult PerOperatorFallback,
    /// <summary>Number of contexts whose calibration learned (<c>Learned=true</c>).</summary>
    int ContextsLearned,
    /// <summary>Number of contexts whose calibration fell through (<c>Learned=false</c>).</summary>
    int ContextsFallenBack,
    /// <summary>Total outcomes considered in the global pool (post-staleness).</summary>
    int TotalOutcomesConsidered);

/// <summary>Pure three-tier hierarchical learner.</summary>
public static class ContextualAdaptiveWeightLearner
{
    public static ContextualWeightResult Learn(
        IEnumerable<ContextualActionOutcome> outcomes,
        DateTimeOffset nowUtc,
        AdaptiveWeightPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        var p = policy ?? new AdaptiveWeightPolicy();
        var all = outcomes.Where(o => o is not null).ToList();

        // Tier 2 + 3 in one shot — 5.1c already nests the global pool.
        var perOpResult = PerOperatorAdaptiveWeightLearner.Learn(
            all.Select(o => o.ToOperatorOutcome()),
            nowUtc,
            p);

        // Tier 1 — finest partition.
        var byContext = new Dictionary<ContextKey, AdaptiveWeightResult>();
        var learned = 0;
        var fellBack = 0;
        foreach (var grp in all.GroupBy(o => o.Context))
        {
            var ctxResult = AdaptiveWeightLearner.Learn(
                grp.Select(o => o.ToPooledOutcome()),
                nowUtc,
                p);
            byContext[grp.Key] = ctxResult;
            if (ctxResult.Learned) learned++;
            else fellBack++;
        }

        return new ContextualWeightResult(
            ByContext:               byContext,
            PerOperatorFallback:     perOpResult,
            ContextsLearned:         learned,
            ContextsFallenBack:      fellBack,
            TotalOutcomesConsidered: perOpResult.TotalOutcomesConsidered);
    }

    /// <summary>
    /// Resolve weights through the three-tier hierarchy. Returns the FIRST tier
    /// whose calibration produced <c>Learned=true</c>:
    /// <list type="number">
    ///   <item>Tier 1: <c>(operatorId, intent, mode)</c> — most specific.</item>
    ///   <item>Tier 2: <c>(operatorId)</c> — per-operator pool.</item>
    ///   <item>Tier 3: global pooled across all operators.</item>
    /// </list>
    /// If no tier learned, the global fallback's (initial) weights are returned.
    /// </summary>
    public static ImpactWeights WeightsFor(
        ContextualWeightResult result,
        string operatorId,
        UserRenderIntent intent,
        RenderMode mode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));

        var key = new ContextKey(operatorId.Trim(), intent, mode);

        // Tier 1
        if (result.ByContext.TryGetValue(key, out var tier1) && tier1.Learned)
            return tier1.Weights;

        // Tier 2
        if (result.PerOperatorFallback.ByOperator.TryGetValue(key.OperatorId, out var tier2) && tier2.Learned)
            return tier2.Weights;

        // Tier 3 (and final initial fallback)
        return result.PerOperatorFallback.GlobalFallback.Weights;
    }

    /// <summary>Diagnostic helper — report which tier <c>WeightsFor</c> would resolve to.</summary>
    public static int ResolvedTier(
        ContextualWeightResult result,
        string operatorId,
        UserRenderIntent intent,
        RenderMode mode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(operatorId))
            throw new ArgumentException("OperatorId must be a non-empty, non-whitespace string.", nameof(operatorId));

        var key = new ContextKey(operatorId.Trim(), intent, mode);

        if (result.ByContext.TryGetValue(key, out var tier1) && tier1.Learned)
            return 1;
        if (result.PerOperatorFallback.ByOperator.TryGetValue(key.OperatorId, out var tier2) && tier2.Learned)
            return 2;
        if (result.PerOperatorFallback.GlobalFallback.Learned)
            return 3;
        return 4; // initial defaults
    }
}
