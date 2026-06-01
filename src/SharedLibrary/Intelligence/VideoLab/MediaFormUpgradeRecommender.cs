// VL.cog.upgrade.recommender — Innovation 5.0b: media-form upgrade recommender.
//
// 5.0 (AssetSlotHeatmap) surfaces hot ingredients with their MediaForm
// breakdown. But operators don't want to scan a table of 50 entries —
// they want a SHORT actionable list: "upgrade these 3 characters to
// Model3D, each appears in ≥10 distinct jobs at ≥80% Image dominance."
//
// 5.0b is the decision primitive that composes 5.0 into that list. Pure
// planner — input is `IReadOnlyList<AssetSlotHeatmapEntry>` (5.0 output),
// output is a ranked list of typed `MediaFormUpgradeRecommendation`s.
//
// Locked properties:
//
//   1. PURE — no I/O, no clock, no DI. Same inputs → same output.
//   2. EligibleUpgrades is a CALLER-PROVIDED map (current → target form).
//      Defaults are sane (Image → Model3D, StaticImage → Image) but the
//      caller can override (e.g. only flag Image → Model3D in a 3D-first
//      campaign, or no upgrades at all in a cost-cut window).
//   3. DOMINANCE GATE — an entry is eligible only if its dominant form
//      (highest count in MediaFormBreakdown) is the EligibleUpgrade key
//      AND its share ≥ MinDominantFormShare.
//   4. SCALE GATE — entry must have ≥ MinDistinctJobs to clear noise.
//   5. CALIBRATED STRENGTH = DominantFormShare × min(DistinctJobCount, 50) / 50,
//      capped at 1.0. Bounded, monotonically increasing in BOTH inputs.
//   6. RANKING — Strength desc; ties → DistinctJobCount desc; ties →
//      Role/Identity ordinal asc (deterministic).
//   7. NEVER recommends an upgrade for an entry where the dominant form
//      is already the target (no "upgrade Model3D to Model3D").

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One actionable upgrade suggestion for a single ingredient.</summary>
public sealed record MediaFormUpgradeRecommendation(
    string Role,
    string Identity,
    AssetMediaForm FromForm,
    AssetMediaForm ToForm,
    int DistinctJobCount,
    int TotalAppearances,
    double DominantFormShare,
    double Strength,
    string Reason);

/// <summary>Tunable policy.</summary>
public sealed record MediaFormUpgradePolicy(
    /// <summary>Minimum distinct jobs an ingredient must appear in to be eligible. Default 10.</summary>
    int MinDistinctJobs = 10,
    /// <summary>Minimum share (0..1) of appearances in the dominant form. Default 0.8.</summary>
    double MinDominantFormShare = 0.8,
    /// <summary>Cap on the recommendations list (top-K). Default 25.</summary>
    int MaxRecommendationsReturned = 25,
    /// <summary>(current → target) upgrade map. Null → use sensible defaults.</summary>
    IReadOnlyDictionary<AssetMediaForm, AssetMediaForm>? EligibleUpgrades = null);

/// <summary>Top-K upgrade recommendations + roll-up.</summary>
public sealed record MediaFormUpgradeReport(
    int EntriesConsidered,
    int RecommendationCount,
    IReadOnlyList<MediaFormUpgradeRecommendation> Recommendations,
    string Reason)
{
    public static MediaFormUpgradeReport Empty(string reason) => new(
        EntriesConsidered:   0,
        RecommendationCount: 0,
        Recommendations:     Array.Empty<MediaFormUpgradeRecommendation>(),
        Reason:              reason);
}

/// <summary>Pure composer over <see cref="AssetSlotHeatmapEntry"/>.</summary>
public static class MediaFormUpgradeRecommender
{
    /// <summary>The defaults applied when caller passes <c>EligibleUpgrades = null</c>.</summary>
    public static readonly IReadOnlyDictionary<AssetMediaForm, AssetMediaForm> DefaultUpgrades =
        new Dictionary<AssetMediaForm, AssetMediaForm>
        {
            [AssetMediaForm.Image]       = AssetMediaForm.Model3D,
            [AssetMediaForm.StaticImage] = AssetMediaForm.Image,
        };

    public static MediaFormUpgradeReport Recommend(
        IEnumerable<AssetSlotHeatmapEntry> entries,
        MediaFormUpgradePolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var p = policy ?? new MediaFormUpgradePolicy();
        if (p.MinDistinctJobs < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinDistinctJobs must be ≥ 1.");
        if (p.MinDominantFormShare < 0 || p.MinDominantFormShare > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinDominantFormShare must be in [0, 1].");
        if (p.MaxRecommendationsReturned < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MaxRecommendationsReturned must be ≥ 1.");

        var upgrades = p.EligibleUpgrades ?? DefaultUpgrades;
        var pool     = entries.Where(e => e is not null).ToList();

        if (pool.Count == 0)
            return MediaFormUpgradeReport.Empty(
                "No heat-map entries supplied — nothing to recommend.");

        var recs = new List<MediaFormUpgradeRecommendation>();
        foreach (var e in pool)
        {
            if (e.DistinctJobCount < p.MinDistinctJobs)        continue;
            if (e.MediaFormBreakdown is null
                || e.MediaFormBreakdown.Count == 0)            continue;
            if (e.TotalAppearances <= 0)                       continue;

            var dominant      = e.MediaFormBreakdown[0]; // 5.0 sorts breakdown by count desc
            var dominantShare = (double)dominant.Count / e.TotalAppearances;
            if (dominantShare < p.MinDominantFormShare)        continue;
            if (!upgrades.TryGetValue(dominant.MediaForm, out var target))
                continue;
            if (target == dominant.MediaForm)                  continue;

            var strength = dominantShare * Math.Min(e.DistinctJobCount, 50) / 50.0;
            if (strength > 1.0) strength = 1.0;

            recs.Add(new MediaFormUpgradeRecommendation(
                Role:              e.Role,
                Identity:          e.Identity,
                FromForm:          dominant.MediaForm,
                ToForm:            target,
                DistinctJobCount:  e.DistinctJobCount,
                TotalAppearances:  e.TotalAppearances,
                DominantFormShare: dominantShare,
                Strength:          strength,
                Reason:            $"'{e.Role}/{e.Identity}' is {dominantShare * 100:F0}% {dominant.MediaForm} across {e.DistinctJobCount} distinct job(s); upgrade to {target} amortises across the catalogue."));
        }

        if (recs.Count == 0)
            return new MediaFormUpgradeReport(
                EntriesConsidered:   pool.Count,
                RecommendationCount: 0,
                Recommendations:     Array.Empty<MediaFormUpgradeRecommendation>(),
                Reason:              $"Considered {pool.Count} entries; none cleared MinDistinctJobs={p.MinDistinctJobs} + MinDominantFormShare={p.MinDominantFormShare:F2} gates with an eligible upgrade.");

        var ordered = recs
            .OrderByDescending(r => r.Strength)
            .ThenByDescending(r => r.DistinctJobCount)
            .ThenBy(r => r.Role,     StringComparer.Ordinal)
            .ThenBy(r => r.Identity, StringComparer.Ordinal)
            .ToList();

        var capped = ordered.Count <= p.MaxRecommendationsReturned
            ? (IReadOnlyList<MediaFormUpgradeRecommendation>)ordered
            : ordered.Take(p.MaxRecommendationsReturned).ToList();

        var top = capped[0];
        return new MediaFormUpgradeReport(
            EntriesConsidered:   pool.Count,
            RecommendationCount: ordered.Count,
            Recommendations:     capped,
            Reason:              $"Considered {pool.Count} entries → {ordered.Count} upgrade recommendation(s); top is '{top.Role}/{top.Identity}' {top.FromForm} → {top.ToForm} @ strength {top.Strength:F2}.");
    }
}
