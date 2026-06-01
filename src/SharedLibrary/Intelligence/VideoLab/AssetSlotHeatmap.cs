// VL.cog.slot.heatmap — Innovation 5.0: asset-slot heatmap (the ingredient axis).
//
// The cognitive layer's 4.x arc reasons about whole visual RECIPES:
//   • 4.2 / 4.7 / 4.9 — match jobs by full DNA / structural fingerprint
//   • 4.8           — group recipes into hot clusters
//
// 5.0 introduces a NEW orthogonal axis: the INGREDIENT level. A single
// character "priest" can appear in 50 different recipes across 200 jobs.
// That character is an ANCHOR ASSET — quietly carrying a huge slice of
// the catalogue. Knowing this lets us:
//
//   • prioritise quality upgrades (high reuse = high ROI on a 3D model upgrade)
//   • pre-render anchor assets once and cache the rendered layers
//   • flag rarely-used assets as eviction / archival candidates
//   • surface "media-form upgrade opportunities" — e.g. a character
//     appearing in 47 jobs as Image and only 3 as Model3D is a candidate
//     for a permanent 3D promotion
//
// Recipes vs ingredients: 4.8 tells you "this exact recipe ran 11 times";
// 5.0 tells you "this exact CHARACTER appeared in 11 different recipes
// across 50 jobs and 78% of the time as Image." Two different cost
// allocations, two different upgrade decisions.
//
// PURE — no I/O, no clock mutation, no DI. Caller harvests
// AssetSlotObservation rows from the cache (one row per
// (job × slot × scene-appearance)) and the planner returns a ranked
// heatmap. READ-ONLY analytics.
//
// Locked properties:
//
//   1. PURE — same inputs → same output.
//   2. ENTRY KEY = (Role, Identity) compared with case-INSENSITIVE
//      ordinal — "Priest", "priest", "PRIEST" collapse into one entry
//      (real-world identity strings drift in case across services).
//   3. RANKING — by DistinctJobCount desc (ties: TotalAppearances desc).
//      DistinctJobCount is the truer "how widely used" signal because
//      one job can repeat the same character across many scenes — that
//      shouldn't outrank an asset reused across many DIFFERENT jobs.
//   4. MEDIA-FORM BREAKDOWN preserved per entry — operator can see
//      "47× Image / 3× Model3D" and decide to permanently upgrade.
//   5. TOP SCENE NUMBERS — top-K scenes the asset appears in (default
//      3) → reveals "lead character appears in scene 1 90% of the time".
//   6. AGE WINDOW + MIN APPEARANCES + MAX RETURNED are policy levers.
//   7. Roll-up totals span ALL surviving entries BEFORE the cap, so the
//      UI shows accurate population-wide load even when only top-K rows
//      are displayed.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One atomic observation: a slot bound for one scene of one job.</summary>
public sealed record AssetSlotObservation(
    Guid JobId,
    string Role,                     // "character" | "prop" | "background" | etc.
    string Identity,                 // "priest" | "lamp" | "temple" | etc.
    AssetMediaForm MediaForm,
    int SceneNumber,
    DateTimeOffset JobCompletedAtUtc);

/// <summary>Per-(Role,Identity) usage breakdown across one media form.</summary>
public sealed record MediaFormUsage(
    AssetMediaForm MediaForm,
    int Count);

/// <summary>One heat-map entry — a single (Role, Identity) ingredient.</summary>
public sealed record AssetSlotHeatmapEntry(
    string Role,
    string Identity,
    int TotalAppearances,
    int DistinctJobCount,
    DateTimeOffset FirstSeenUtc,
    DateTimeOffset LastSeenUtc,
    IReadOnlyList<MediaFormUsage> MediaFormBreakdown,
    IReadOnlyList<int> TopSceneNumbers);

/// <summary>Tunable population-level policy.</summary>
public sealed record AssetSlotHeatmapPolicy(
    /// <summary>Drop entries appearing fewer than this many times. Default 2 — singletons are noise.</summary>
    int MinAppearances = 2,
    /// <summary>Optional age window — null means "consider all history".</summary>
    TimeSpan? MaxAge = null,
    /// <summary>Hard cap on entries returned (top-K).</summary>
    int MaxEntriesReturned = 50,
    /// <summary>How many top scenes per entry to surface.</summary>
    int TopSceneSlots = 3);

/// <summary>Population summary: ranked heatmap + roll-up totals.</summary>
public sealed record AssetSlotHeatmapReport(
    int ObservationsConsidered,
    int EntryCount,
    int TotalAppearancesAcrossEntries,
    int TotalDistinctJobsAcrossEntries,
    IReadOnlyList<AssetSlotHeatmapEntry> Entries,
    string Reason)
{
    public static AssetSlotHeatmapReport Empty(string reason) => new(
        ObservationsConsidered:        0,
        EntryCount:                    0,
        TotalAppearancesAcrossEntries: 0,
        TotalDistinctJobsAcrossEntries:0,
        Entries:                       Array.Empty<AssetSlotHeatmapEntry>(),
        Reason:                        reason);
}

/// <summary>Pure population planner — surfaces hot ingredients across the catalogue.</summary>
public static class AssetSlotHeatmap
{
    /// <param name="observations">Population — one row per (job × slot × scene-appearance).</param>
    /// <param name="nowUtc">Caller-supplied clock.</param>
    /// <param name="policy">Optional — defaults to <c>new AssetSlotHeatmapPolicy()</c>.</param>
    public static AssetSlotHeatmapReport Compute(
        IEnumerable<AssetSlotObservation> observations,
        DateTimeOffset nowUtc,
        AssetSlotHeatmapPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(observations);
        var p = policy ?? new AssetSlotHeatmapPolicy();
        if (p.MinAppearances < 2)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinAppearances must be ≥ 2 (singletons are not anchors).");
        if (p.MaxEntriesReturned < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MaxEntriesReturned must be ≥ 1.");
        if (p.TopSceneSlots < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "TopSceneSlots must be ≥ 1.");

        var filtered = observations
            .Where(o => o is not null)
            .Where(o => !string.IsNullOrWhiteSpace(o.Role))
            .Where(o => !string.IsNullOrWhiteSpace(o.Identity))
            .Where(o => p.MaxAge is null
                        || nowUtc - o.JobCompletedAtUtc <= p.MaxAge.Value)
            .ToList();

        if (filtered.Count == 0)
            return AssetSlotHeatmapReport.Empty(
                "No observations in window — nothing to heat-map.");

        var entries = filtered
            .GroupBy(o => (
                Role:     o.Role.Trim().ToLowerInvariant(),
                Identity: o.Identity.Trim().ToLowerInvariant()))
            .Where(g => g.Count() >= p.MinAppearances)
            .Select(g =>
            {
                var ordered          = g.OrderBy(o => o.JobCompletedAtUtc).ToList();
                var totalAppearances = ordered.Count;
                var distinctJobs     = ordered.Select(o => o.JobId).Distinct().Count();

                var mediaFormBreakdown = ordered
                    .GroupBy(o => o.MediaForm)
                    .Select(mg => new MediaFormUsage(mg.Key, mg.Count()))
                    .OrderByDescending(u => u.Count)
                    .ThenBy(u => u.MediaForm)
                    .ToList();

                var topScenes = ordered
                    .GroupBy(o => o.SceneNumber)
                    .OrderByDescending(sg => sg.Count())
                    .ThenBy(sg => sg.Key)
                    .Take(p.TopSceneSlots)
                    .Select(sg => sg.Key)
                    .ToList();

                return new AssetSlotHeatmapEntry(
                    Role:               g.Key.Role,
                    Identity:           g.Key.Identity,
                    TotalAppearances:   totalAppearances,
                    DistinctJobCount:   distinctJobs,
                    FirstSeenUtc:       ordered[0].JobCompletedAtUtc,
                    LastSeenUtc:        ordered[^1].JobCompletedAtUtc,
                    MediaFormBreakdown: mediaFormBreakdown,
                    TopSceneNumbers:    topScenes);
            })
            .OrderByDescending(e => e.DistinctJobCount)
            .ThenByDescending(e => e.TotalAppearances)
            .ThenBy(e => e.Role,     StringComparer.Ordinal)
            .ThenBy(e => e.Identity, StringComparer.Ordinal)
            .ToList();

        if (entries.Count == 0)
            return new AssetSlotHeatmapReport(
                ObservationsConsidered:        filtered.Count,
                EntryCount:                    0,
                TotalAppearancesAcrossEntries: 0,
                TotalDistinctJobsAcrossEntries:0,
                Entries:                       Array.Empty<AssetSlotHeatmapEntry>(),
                Reason:                        $"Considered {filtered.Count} observation(s); no (Role,Identity) appeared ≥{p.MinAppearances} times.");

        // Roll-ups span ALL surviving entries — the cap only limits the displayed list.
        var totalAppearancesAcross = entries.Sum(e => e.TotalAppearances);
        var totalDistinctJobsAcross = entries.Sum(e => e.DistinctJobCount);

        var capped = entries.Count <= p.MaxEntriesReturned
            ? (IReadOnlyList<AssetSlotHeatmapEntry>)entries
            : entries.Take(p.MaxEntriesReturned).ToList();

        var top = capped[0];
        return new AssetSlotHeatmapReport(
            ObservationsConsidered:        filtered.Count,
            EntryCount:                    entries.Count,
            TotalAppearancesAcrossEntries: totalAppearancesAcross,
            TotalDistinctJobsAcrossEntries:totalDistinctJobsAcross,
            Entries:                       capped,
            Reason:                        $"Heat-mapped {filtered.Count} observation(s) into {entries.Count} ingredient(s); hottest is '{top.Role}/{top.Identity}' across {top.DistinctJobCount} distinct job(s) ({top.TotalAppearances} total appearances).");
    }
}
