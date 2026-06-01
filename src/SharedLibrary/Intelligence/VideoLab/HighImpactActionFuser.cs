// VL.cog.impact.fuser — Innovation 5.1: cross-axis high-impact action fuser.
//
// The cognitive layer now has TWO complete decision arcs:
//   • Recipe arc:     4.2 → 4.7 → 4.8 → 4.9
//   • Ingredient arc: 5.0 → 5.0b
//
// Both produce ranked action lists in their own native units:
//   • CousinCluster.EstimatedSavingsMs  ∈ [0, +∞) — wall-clock saving
//   • MediaFormUpgradeRecommendation.Strength ∈ [0, 1] — abstract score
//
// 5.1 is the META-DECISION above both arcs: given finite operator
// attention (a 60-minute weekly review), what are the top N actions
// worth doing this week REGARDLESS of axis?
//
// Cross-axis fusion needs a NORMALISED IMPACT SCORE that puts both
// units on the same [0, 1] bar:
//
//   • Cluster impact = min(savingsMs, ImpactSaturationMs) / ImpactSaturationMs
//     The saturation knob (default 1 hour) defines "the highest impact
//     possible per cluster" — anything above that is treated as 1.0.
//     Below the knob, impact scales linearly. This prevents one
//     gargantuan cluster (e.g. 47-hour-savings outlier) from drowning
//     out every other action in the list.
//
//   • Upgrade impact = Strength    (already in [0, 1])
//
//   • Both can be axis-weighted via ImpactWeights — a 3D-first campaign
//     might bias upgrades higher; a wall-time-cut window might bias
//     clusters higher. Default is equal weight (1.0 each).
//
// Locked properties:
//
//   1. PURE — no I/O, no clock, no DI. Same inputs → same output.
//   2. NORMALISATION is bounded — no axis can dominate via raw scale.
//   3. WEIGHTS are CALLER-PROVIDED with sane defaults; >0 required.
//   4. RANKING — ImpactScore desc; ties → Kind asc (Cluster < Upgrade
//      gives clusters a deterministic edge in true ties); ties →
//      Subject ordinal asc.
//   5. ACTIONS preserve their original raw values so downstream UIs
//      can still display "saves 23m" or "strength 0.85" rather than
//      the normalised score.
//   6. Top-K cap is operator-tunable but never below 1.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The two action kinds the fuser merges.</summary>
public enum HighImpactActionKind
{
    /// <summary>Promote a recipe cluster to voice-only re-render (4.8 source).</summary>
    PromoteClusterToVoiceOnly = 0,
    /// <summary>Upgrade an ingredient's media form (5.0b source).</summary>
    UpgradeIngredientMediaForm = 1,
}

/// <summary>One unified action — comparable across axes via normalised impact.</summary>
public sealed record HighImpactAction(
    HighImpactActionKind Kind,
    string Subject,
    double ImpactScore,
    double WeightedImpactScore,
    long? RawClusterSavingsMs,
    double? RawUpgradeStrength,
    string Detail,
    string Reason);

/// <summary>Optional per-axis weight bias.</summary>
public sealed record ImpactWeights(
    double ClusterWeight = 1.0,
    double UpgradeWeight = 1.0);

/// <summary>Tunable fuser policy.</summary>
public sealed record HighImpactFuserPolicy(
    /// <summary>Wall-clock saturation point for cluster normalisation. Default 1h.</summary>
    long ImpactSaturationMs = 3_600_000,
    /// <summary>Cap on returned action list (top-K). Default 10.</summary>
    int MaxActionsReturned = 10,
    /// <summary>Optional per-axis weights — null → equal weight.</summary>
    ImpactWeights? Weights = null);

/// <summary>Final fused report.</summary>
public sealed record HighImpactReport(
    int ClustersConsidered,
    int UpgradesConsidered,
    int ActionCount,
    IReadOnlyList<HighImpactAction> Actions,
    string Reason)
{
    public static HighImpactReport Empty(string reason) => new(
        ClustersConsidered: 0,
        UpgradesConsidered: 0,
        ActionCount:        0,
        Actions:            Array.Empty<HighImpactAction>(),
        Reason:             reason);
}

/// <summary>Pure cross-axis composer that fuses cluster + upgrade actions.</summary>
public static class HighImpactActionFuser
{
    /// <param name="clusters">Output rows from <c>CousinClusterCompactor</c>.</param>
    /// <param name="upgrades">Output rows from <c>MediaFormUpgradeRecommender</c>.</param>
    /// <param name="policy">Optional — defaults to <c>new HighImpactFuserPolicy()</c>.</param>
    public static HighImpactReport Fuse(
        IEnumerable<CousinCluster> clusters,
        IEnumerable<MediaFormUpgradeRecommendation> upgrades,
        HighImpactFuserPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(clusters);
        ArgumentNullException.ThrowIfNull(upgrades);
        var p = policy ?? new HighImpactFuserPolicy();
        if (p.ImpactSaturationMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "ImpactSaturationMs must be > 0.");
        if (p.MaxActionsReturned < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MaxActionsReturned must be ≥ 1.");
        var w = p.Weights ?? new ImpactWeights();
        if (w.ClusterWeight <= 0 || w.UpgradeWeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "Weights must be > 0.");

        var clusterList = clusters.Where(c => c is not null).ToList();
        var upgradeList = upgrades.Where(u => u is not null).ToList();

        if (clusterList.Count == 0 && upgradeList.Count == 0)
            return HighImpactReport.Empty(
                "No clusters and no upgrades supplied — nothing to fuse.");

        var actions = new List<HighImpactAction>(clusterList.Count + upgradeList.Count);

        foreach (var c in clusterList)
        {
            if (c.EstimatedSavingsMs <= 0) continue;
            var raw       = c.EstimatedSavingsMs;
            var clamped   = Math.Min(raw, p.ImpactSaturationMs);
            var impact    = (double)clamped / p.ImpactSaturationMs;
            var weighted  = impact * w.ClusterWeight;
            actions.Add(new HighImpactAction(
                Kind:                HighImpactActionKind.PromoteClusterToVoiceOnly,
                Subject:             c.StructuralFingerprint,
                ImpactScore:         impact,
                WeightedImpactScore: weighted,
                RawClusterSavingsMs: raw,
                RawUpgradeStrength:  null,
                Detail:              $"{c.RenderCount} renders × ~{raw}ms voice-only savings",
                Reason:              $"Cluster {c.StructuralFingerprint[..Math.Min(12, c.StructuralFingerprint.Length)]}… has {c.RenderCount} re-renders across {c.DistinctScriptCount} script(s); promoting to voice-only saves ~{raw}ms."));
        }

        foreach (var u in upgradeList)
        {
            if (u.Strength <= 0) continue;
            var weighted = u.Strength * w.UpgradeWeight;
            actions.Add(new HighImpactAction(
                Kind:                HighImpactActionKind.UpgradeIngredientMediaForm,
                Subject:             $"{u.Role}/{u.Identity}",
                ImpactScore:         u.Strength,
                WeightedImpactScore: weighted,
                RawClusterSavingsMs: null,
                RawUpgradeStrength:  u.Strength,
                Detail:              $"{u.FromForm} → {u.ToForm} across {u.DistinctJobCount} jobs",
                Reason:              u.Reason));
        }

        if (actions.Count == 0)
            return new HighImpactReport(
                ClustersConsidered: clusterList.Count,
                UpgradesConsidered: upgradeList.Count,
                ActionCount:        0,
                Actions:            Array.Empty<HighImpactAction>(),
                Reason:             $"Considered {clusterList.Count} cluster(s) + {upgradeList.Count} upgrade(s); none had positive impact.");

        var ordered = actions
            .OrderByDescending(a => a.WeightedImpactScore)
            .ThenBy(a => a.Kind)                                 // Cluster < Upgrade in true ties
            .ThenBy(a => a.Subject, StringComparer.Ordinal)
            .ToList();

        var capped = ordered.Count <= p.MaxActionsReturned
            ? (IReadOnlyList<HighImpactAction>)ordered
            : ordered.Take(p.MaxActionsReturned).ToList();

        var top = capped[0];
        return new HighImpactReport(
            ClustersConsidered: clusterList.Count,
            UpgradesConsidered: upgradeList.Count,
            ActionCount:        ordered.Count,
            Actions:            capped,
            Reason:             $"Fused {clusterList.Count} cluster(s) + {upgradeList.Count} upgrade(s) → {ordered.Count} action(s); top is {top.Kind} '{top.Subject}' @ weighted impact {top.WeightedImpactScore:F2}.");
    }
}
