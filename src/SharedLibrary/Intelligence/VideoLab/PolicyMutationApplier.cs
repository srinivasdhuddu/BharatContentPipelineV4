// ============================================================================
// PolicyMutationApplier — Innovation 5.8g
// ============================================================================
// SEVENTEENTH FUSION. The APPLY axis. 5.8f recommends mutations; 5.8g APPLIES
// them — folding a list of PolicyMutationRecommendation rows into a
// concrete mutated ClusterAwareBudgetPolicy. The first lab primitive that
// PRODUCES a new policy record from a list of structured advice.
//
// Pure: deterministic, no clock, no I/O. The applier knows which knobs of
// ClusterAwareBudgetPolicy are wired (BudgetMs, PadCoefficient,
// DiscountPerSharedIngredient, JaccardThreshold) and silently skips the
// rest (PrewarmTopK, MaxRecommendations belong to 5.7c6e/5.3 policies, not
// to 5.5d). Skipped recs are surfaced for the operator UI.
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

/// <summary>One application result row — what was applied or why it was skipped.</summary>
public sealed record AppliedMutation(
    string Knob,
    bool WasApplied,
    double BeforeValue,
    double AfterValue,
    double Multiplier,
    string SkipReason);

/// <summary>Tunable knobs for 5.8g.</summary>
public sealed record PolicyMutationApplyPolicy(
    bool ApplyUrgentOnly = false,
    double MaxBudgetMultiplier = 4.0,
    double MaxPadMultiplier = 4.0)
{
    public static PolicyMutationApplyPolicy Default { get; } = new();

    public double MaxBudgetMultiplier { get; init; } = MaxBudgetMultiplier > 0
        ? MaxBudgetMultiplier
        : throw new ArgumentOutOfRangeException(nameof(MaxBudgetMultiplier));

    public double MaxPadMultiplier { get; init; } = MaxPadMultiplier > 0
        ? MaxPadMultiplier
        : throw new ArgumentOutOfRangeException(nameof(MaxPadMultiplier));
}

/// <summary>Final apply envelope.</summary>
public sealed record PolicyMutationApplyReport(
    ClusterAwareBudgetPolicy BasePolicy,
    ClusterAwareBudgetPolicy MutatedPolicy,
    IReadOnlyList<AppliedMutation> AppliedMutations,
    int AppliedCount,
    int SkippedCount,
    string Reason,
    PolicyMutationApplyPolicy AppliedPolicy);

/// <summary>Pure projection. SEVENTEENTH FUSION — apply axis.</summary>
public static class PolicyMutationApplier
{
    private const string Ns = "VL.cog.apply";

    // Knob names recognised by ClusterAwareBudgetPolicy.
    private const string KnobBudgetMs                    = "BudgetMs";
    private const string KnobPadCoefficient              = "PadCoefficient";
    private const string KnobDiscountPerSharedIngredient = "DiscountPerSharedIngredient";
    private const string KnobJaccardThreshold            = "JaccardThreshold";

    public static PolicyMutationApplyReport Apply(
        ClusterAwareBudgetPolicy basePolicy,
        IEnumerable<PolicyMutationRecommendation> recommendations,
        PolicyMutationApplyPolicy? policy = null)
    {
        if (basePolicy is null) throw new ArgumentNullException(nameof(basePolicy));
        if (recommendations is null) throw new ArgumentNullException(nameof(recommendations));
        policy ??= PolicyMutationApplyPolicy.Default;

        var recList = recommendations.Where(r => r is not null).ToList();
        var rows = new List<AppliedMutation>(capacity: recList.Count);

        var current = basePolicy;

        foreach (var rec in recList)
        {
            if (policy.ApplyUrgentOnly && rec.Urgency != RecommendationUrgency.Urgent)
            {
                rows.Add(new AppliedMutation(
                    Knob:        rec.Knob,
                    WasApplied:  false,
                    BeforeValue: 0, AfterValue: 0,
                    Multiplier:  rec.SuggestedMultiplier,
                    SkipReason:  $"urgency-below-threshold ({rec.Urgency})"));
                continue;
            }

            switch (rec.Knob)
            {
                case KnobBudgetMs:
                {
                    var clamped = Math.Clamp(rec.SuggestedMultiplier, 1.0 / policy.MaxBudgetMultiplier, policy.MaxBudgetMultiplier);
                    var before = current.BudgetMs;
                    var after = Math.Max(1L, (long)(before * clamped));
                    current = current with { BudgetMs = after };
                    rows.Add(new AppliedMutation(
                        Knob: rec.Knob, WasApplied: true,
                        BeforeValue: before, AfterValue: after,
                        Multiplier: clamped, SkipReason: ""));
                    break;
                }
                case KnobPadCoefficient:
                {
                    var clamped = Math.Clamp(rec.SuggestedMultiplier, 1.0 / policy.MaxPadMultiplier, policy.MaxPadMultiplier);
                    var before = current.PadCoefficient;
                    var after = Math.Max(0.0, before * clamped);
                    current = current with { PadCoefficient = after };
                    rows.Add(new AppliedMutation(
                        Knob: rec.Knob, WasApplied: true,
                        BeforeValue: before, AfterValue: after,
                        Multiplier: clamped, SkipReason: ""));
                    break;
                }
                case KnobDiscountPerSharedIngredient:
                {
                    var before = current.DiscountPerSharedIngredient;
                    var after = Math.Max(0.0, before * rec.SuggestedMultiplier);
                    current = current with { DiscountPerSharedIngredient = after };
                    rows.Add(new AppliedMutation(
                        Knob: rec.Knob, WasApplied: true,
                        BeforeValue: before, AfterValue: after,
                        Multiplier: rec.SuggestedMultiplier, SkipReason: ""));
                    break;
                }
                case KnobJaccardThreshold:
                {
                    var before = current.JaccardThreshold;
                    var after = Math.Clamp(before * rec.SuggestedMultiplier, 0.0, 1.0);
                    current = current with { JaccardThreshold = after };
                    rows.Add(new AppliedMutation(
                        Knob: rec.Knob, WasApplied: true,
                        BeforeValue: before, AfterValue: after,
                        Multiplier: rec.SuggestedMultiplier, SkipReason: ""));
                    break;
                }
                default:
                {
                    rows.Add(new AppliedMutation(
                        Knob:        rec.Knob,
                        WasApplied:  false,
                        BeforeValue: 0, AfterValue: 0,
                        Multiplier:  rec.SuggestedMultiplier,
                        SkipReason:  "knob-not-in-ClusterAwareBudgetPolicy"));
                    break;
                }
            }
        }

        var applied = rows.Count(r => r.WasApplied);
        var skipped = rows.Count - applied;
        var reason = $"{Ns}: applied={applied} skipped={skipped}";

        return new PolicyMutationApplyReport(
            BasePolicy:        basePolicy,
            MutatedPolicy:     current,
            AppliedMutations:  rows,
            AppliedCount:      applied,
            SkippedCount:      skipped,
            Reason:            reason,
            AppliedPolicy:     policy);
    }
}
