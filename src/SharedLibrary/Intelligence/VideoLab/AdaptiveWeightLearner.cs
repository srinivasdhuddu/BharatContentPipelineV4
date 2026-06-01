// VL.cog.adaptive.weights — Innovation 5.1b: adaptive weight learner.
//
// 5.1 (HighImpactActionFuser) takes static ImpactWeights — the same
// (1.0, 1.0) every week unless an operator hand-tunes a config file.
// But operators ALREADY reveal their preferences every time they
// approve or dismiss an action: if they approve 8 of 10 cluster actions
// and dismiss 9 of 10 upgrade actions, the system should LEARN to bias
// future ranking toward clusters — without a config file, without a
// retrain, without an ML pipeline.
//
// 5.1b is the pure feedback-loop closer. Input is a flat list of
// ActionOutcome rows (the caller manages persistence). Output is a
// calibrated ImpactWeights that drops straight into 5.1's policy.
//
// Locked properties:
//
//   1. PURE — same outcomes + clock + policy → same weights.
//   2. TRANSPARENT — every weight ships with diagnostic approval rates,
//      sample counts, and a Reason string. No black-box "magic" here.
//   3. SAFETY VALVE — when ANY kind has fewer than MinOutcomesPerKind
//      observations in the window, learning is SKIPPED entirely; the
//      caller-supplied initial weights pass through untouched. Tiny
//      sample sizes lead to wild weight swings; defence-in-depth.
//   4. STALENESS — operator preferences drift; MaxOutcomeAge filters
//      outcomes outside the window before learning.
//   5. SNOOZED outcomes are NEUTRAL — they neither approve nor dismiss
//      (the operator deferred, not decided). They count toward the
//      MinOutcomesPerKind sample threshold but contribute to neither
//      numerator of approvalRate.
//   6. CALIBRATION FORMULA:
//        target = initial × (1 + LearningRate × (2·approvalRate − 1))
//      At approvalRate=1.0 → target = initial × (1 + LR)
//      At approvalRate=0.5 → target = initial (no nudge)
//      At approvalRate=0.0 → target = initial × (1 − LR)
//      Clamped to [MinWeight, MaxWeight] to prevent runaway swings.
//   7. APPROVAL RATE = approved / (approved + dismissed). Snoozed not
//      counted in the denominator (they're truly neutral).

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The three terminal states an operator can pick for an action.</summary>
public enum ActionOutcomeDecision
{
    /// <summary>Operator approved the action — strong positive signal.</summary>
    Approved  = 0,
    /// <summary>Operator dismissed the action — strong negative signal.</summary>
    Dismissed = 1,
    /// <summary>Operator deferred — neutral signal, counts toward sample size only.</summary>
    Snoozed   = 2,
}

/// <summary>One historical operator decision on a fused action.</summary>
public sealed record ActionOutcome(
    HighImpactActionKind Kind,
    ActionOutcomeDecision Decision,
    DateTimeOffset RecordedAtUtc);

/// <summary>Tunable learning policy.</summary>
public sealed record AdaptiveWeightPolicy(
    /// <summary>Starting weight before any learning is applied.</summary>
    double InitialClusterWeight = 1.0,
    /// <summary>Starting weight before any learning is applied.</summary>
    double InitialUpgradeWeight = 1.0,
    /// <summary>How aggressively to nudge weights from observed approval rates. ∈ [0, 1].</summary>
    double LearningRate = 0.4,
    /// <summary>Floor — never let an axis drop below this.</summary>
    double MinWeight = 0.1,
    /// <summary>Ceiling — never let an axis dominate beyond this.</summary>
    double MaxWeight = 5.0,
    /// <summary>Optional staleness window — null means consider all history.</summary>
    TimeSpan? MaxOutcomeAge = null,
    /// <summary>Minimum samples per kind before any learning is applied. Defence-in-depth against tiny n.</summary>
    int MinOutcomesPerKind = 5);

/// <summary>Calibrated weights + diagnostic.</summary>
public sealed record AdaptiveWeightResult(
    ImpactWeights Weights,
    int OutcomesConsidered,
    int ClusterSampleCount,
    int UpgradeSampleCount,
    double ClusterApprovalRate,
    double UpgradeApprovalRate,
    bool Learned,
    string Reason);

/// <summary>Pure feedback-loop closer over <see cref="ActionOutcome"/> history.</summary>
public static class AdaptiveWeightLearner
{
    public static AdaptiveWeightResult Learn(
        IEnumerable<ActionOutcome> outcomes,
        DateTimeOffset nowUtc,
        AdaptiveWeightPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        var p = policy ?? new AdaptiveWeightPolicy();
        if (p.InitialClusterWeight <= 0 || p.InitialUpgradeWeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "Initial weights must be > 0.");
        if (p.LearningRate < 0 || p.LearningRate > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "LearningRate must be in [0, 1].");
        if (p.MinWeight <= 0 || p.MaxWeight <= p.MinWeight)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinWeight must be > 0 and MaxWeight must be > MinWeight.");
        if (p.MinOutcomesPerKind < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinOutcomesPerKind must be ≥ 1.");

        var initial = new ImpactWeights(
            ClusterWeight: p.InitialClusterWeight,
            UpgradeWeight: p.InitialUpgradeWeight);

        var inWindow = outcomes
            .Where(o => o is not null)
            .Where(o => p.MaxOutcomeAge is null
                        || nowUtc - o.RecordedAtUtc <= p.MaxOutcomeAge.Value)
            .ToList();

        if (inWindow.Count == 0)
            return new AdaptiveWeightResult(
                Weights:               initial,
                OutcomesConsidered:    0,
                ClusterSampleCount:    0,
                UpgradeSampleCount:    0,
                ClusterApprovalRate:   0,
                UpgradeApprovalRate:   0,
                Learned:               false,
                Reason:                "No outcomes in window — pass-through initial weights.");

        var clusterAll = inWindow.Where(o => o.Kind == HighImpactActionKind.PromoteClusterToVoiceOnly).ToList();
        var upgradeAll = inWindow.Where(o => o.Kind == HighImpactActionKind.UpgradeIngredientMediaForm).ToList();

        if (clusterAll.Count < p.MinOutcomesPerKind || upgradeAll.Count < p.MinOutcomesPerKind)
        {
            return new AdaptiveWeightResult(
                Weights:               initial,
                OutcomesConsidered:    inWindow.Count,
                ClusterSampleCount:    clusterAll.Count,
                UpgradeSampleCount:    upgradeAll.Count,
                ClusterApprovalRate:   ApprovalRate(clusterAll),
                UpgradeApprovalRate:   ApprovalRate(upgradeAll),
                Learned:               false,
                Reason:                $"Insufficient samples (cluster={clusterAll.Count}, upgrade={upgradeAll.Count}, threshold={p.MinOutcomesPerKind}) — pass-through initial weights.");
        }

        var clusterRate = ApprovalRate(clusterAll);
        var upgradeRate = ApprovalRate(upgradeAll);

        var clusterTarget = Clamp(
            p.InitialClusterWeight * (1.0 + p.LearningRate * (2.0 * clusterRate - 1.0)),
            p.MinWeight, p.MaxWeight);
        var upgradeTarget = Clamp(
            p.InitialUpgradeWeight * (1.0 + p.LearningRate * (2.0 * upgradeRate - 1.0)),
            p.MinWeight, p.MaxWeight);

        return new AdaptiveWeightResult(
            Weights:               new ImpactWeights(clusterTarget, upgradeTarget),
            OutcomesConsidered:    inWindow.Count,
            ClusterSampleCount:    clusterAll.Count,
            UpgradeSampleCount:    upgradeAll.Count,
            ClusterApprovalRate:   clusterRate,
            UpgradeApprovalRate:   upgradeRate,
            Learned:               true,
            Reason:                $"Learned weights from {inWindow.Count} outcome(s): cluster approval {clusterRate:F2} → weight {clusterTarget:F2}; upgrade approval {upgradeRate:F2} → weight {upgradeTarget:F2}.");
    }

    /// <summary>Approval rate = approved / (approved + dismissed). Snoozed are NOT counted in the denominator.</summary>
    internal static double ApprovalRate(IReadOnlyList<ActionOutcome> samples)
    {
        if (samples.Count == 0) return 0.0;
        var approved  = samples.Count(s => s.Decision == ActionOutcomeDecision.Approved);
        var dismissed = samples.Count(s => s.Decision == ActionOutcomeDecision.Dismissed);
        var denom     = approved + dismissed;
        return denom == 0 ? 0.5 : (double)approved / denom;
    }

    private static double Clamp(double value, double min, double max) =>
        value < min ? min : (value > max ? max : value);
}
