// VL.cog.cluster.compactor — Innovation 4.8: cousin-cluster compactor.
//
// 4.2 (DNA cache) answers: "is THIS exact job a duplicate?"
// 4.7 (StructuralNeighborhoodPlanner) answers: "does THIS job have visual cousins?"
// 4.8 answers a STRATEGIC question across the whole population:
//   "Which visual recipes have I been paying to render OVER AND OVER?"
//
// The compactor groups every candidate row by structural fingerprint,
// keeps only clusters with ≥ MinClusterSize members, and ranks them by
// total wall-time invested. Each cluster surfaces:
//
//   • how many times that exact visual recipe has been re-rendered
//   • how many DISTINCT scripts shared the visual (= translation/AB
//     test count — the genuine "cousin density")
//   • total wall-time burnt across the cluster
//   • projected SAVINGS if every redundant render in the cluster had
//     been a voice-only re-render of the first one
//
// "Redundant render" = every render after the first (the first one
// HAD to render fresh; renders 2..N could have been voice-only). So
// for a cluster of N renders with mean wall-time W:
//
//     RedundantRenders        = N - 1
//     WallTimeBurntRedundant  = sum(wallTime) - earliest.wallTime
//     Savings                 = WallTimeBurntRedundant × ratio
//
// PURE — no I/O, no clock mutation. Caller supplies population + ratio.
// READ-ONLY — does NOT mutate or remove any cache rows. Pure analytics.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One cluster row — N renders that share a structural fingerprint.</summary>
public sealed record CousinCluster(
    string StructuralFingerprint,
    int RenderCount,
    int DistinctScriptCount,
    UserRenderIntent Intent,
    RenderMode DominantMode,
    long TotalWallTimeMs,
    long RedundantWallTimeMs,
    long EstimatedSavingsMs,
    DateTimeOffset EarliestCompletedUtc,
    DateTimeOffset LatestCompletedUtc,
    IReadOnlyList<Guid> JobIds);

/// <summary>Tunable population-level policy.</summary>
public sealed record CousinClusterPolicy(
    /// <summary>Minimum members for a structural FP to be reported as a "hot" cluster. Default 2 — singletons are noise.</summary>
    int MinClusterSize = 2,
    /// <summary>Same wall-clock saving fraction as 4.7 (voice-only re-render).</summary>
    double VoiceOnlyReRenderSavingsRatio = 0.65,
    /// <summary>Optional age window — null means "consider all history".</summary>
    TimeSpan? MaxClusterAge = null,
    /// <summary>Hard cap on clusters returned — top-K by RedundantWallTimeMs descending.</summary>
    int MaxClustersReturned = 25);

/// <summary>Population summary: top-K hot clusters + roll-up totals.</summary>
public sealed record CousinClusterReport(
    int CandidatesConsidered,
    int ClusterCount,
    long TotalRedundantWallTimeMs,
    long TotalEstimatedSavingsMs,
    IReadOnlyList<CousinCluster> Clusters,
    string Reason)
{
    public static CousinClusterReport Empty(string reason) => new(
        CandidatesConsidered:    0,
        ClusterCount:            0,
        TotalRedundantWallTimeMs:0,
        TotalEstimatedSavingsMs: 0,
        Clusters:                Array.Empty<CousinCluster>(),
        Reason:                  reason);
}

/// <summary>Pure compactor. Surfaces redundant-render hotspots across the cache.</summary>
public static class CousinClusterCompactor
{
    /// <param name="candidates">Population — typically the full RenderOutputCache snapshot.</param>
    /// <param name="nowUtc">Caller-supplied clock.</param>
    /// <param name="policy">Optional — defaults to <c>new CousinClusterPolicy()</c>.</param>
    public static CousinClusterReport Compact(
        IEnumerable<StructuralNeighborCandidate> candidates,
        DateTimeOffset nowUtc,
        CousinClusterPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var p = policy ?? new CousinClusterPolicy();
        if (p.MinClusterSize < 2)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MinClusterSize must be ≥ 2 (singletons are not clusters).");
        if (p.VoiceOnlyReRenderSavingsRatio < 0 || p.VoiceOnlyReRenderSavingsRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "VoiceOnlyReRenderSavingsRatio must be in [0, 1].");
        if (p.MaxClustersReturned < 1)
            throw new ArgumentOutOfRangeException(nameof(policy),
                "MaxClustersReturned must be ≥ 1.");

        var filtered = candidates
            .Where(c => c is not null)
            .Where(c => !string.IsNullOrWhiteSpace(c.StructuralFingerprint))
            .Where(c => p.MaxClusterAge is null
                        || nowUtc - c.CompletedAtUtc <= p.MaxClusterAge.Value)
            .ToList();

        if (filtered.Count == 0)
            return CousinClusterReport.Empty(
                "No candidates in window — nothing to compact.");

        var clusters = filtered
            .GroupBy(c => c.StructuralFingerprint, StringComparer.Ordinal)
            .Where(g => g.Count() >= p.MinClusterSize)
            .Select(g =>
            {
                var ordered    = g.OrderBy(c => c.CompletedAtUtc).ToList();
                var earliest   = ordered[0];
                var totalWall  = ordered.Sum(c => c.ActualWallTimeMs);
                var redundant  = totalWall - earliest.ActualWallTimeMs;
                var savings    = (long)(redundant * p.VoiceOnlyReRenderSavingsRatio);
                var distinctSc = ordered.Select(c => c.ScriptHash).Distinct(StringComparer.Ordinal).Count();
                // Dominant mode within the cluster — most frequent, ties broken by first-seen.
                var domMode = ordered
                    .GroupBy(c => c.DominantMode)
                    .OrderByDescending(grp => grp.Count())
                    .First().Key;
                var domIntent = ordered
                    .GroupBy(c => c.Intent)
                    .OrderByDescending(grp => grp.Count())
                    .First().Key;

                return new CousinCluster(
                    StructuralFingerprint: g.Key,
                    RenderCount:           ordered.Count,
                    DistinctScriptCount:   distinctSc,
                    Intent:                domIntent,
                    DominantMode:          domMode,
                    TotalWallTimeMs:       totalWall,
                    RedundantWallTimeMs:   redundant,
                    EstimatedSavingsMs:    savings,
                    EarliestCompletedUtc:  earliest.CompletedAtUtc,
                    LatestCompletedUtc:    ordered[^1].CompletedAtUtc,
                    JobIds:                ordered.Select(c => c.JobId).ToList());
            })
            .OrderByDescending(c => c.RedundantWallTimeMs)
            .ThenByDescending(c => c.RenderCount)
            .ToList();

        if (clusters.Count == 0)
            return new CousinClusterReport(
                CandidatesConsidered:    filtered.Count,
                ClusterCount:            0,
                TotalRedundantWallTimeMs:0,
                TotalEstimatedSavingsMs: 0,
                Clusters:                Array.Empty<CousinCluster>(),
                Reason:                  $"Considered {filtered.Count} candidate(s); no structural FP appeared ≥{p.MinClusterSize} times.");

        var totalRedundant = clusters.Sum(c => c.RedundantWallTimeMs);
        var totalSavings   = clusters.Sum(c => c.EstimatedSavingsMs);

        var capped = clusters.Count <= p.MaxClustersReturned
            ? (IReadOnlyList<CousinCluster>)clusters
            : clusters.Take(p.MaxClustersReturned).ToList();

        return new CousinClusterReport(
            CandidatesConsidered:    filtered.Count,
            ClusterCount:            clusters.Count,
            TotalRedundantWallTimeMs:totalRedundant,
            TotalEstimatedSavingsMs: totalSavings,
            Clusters:                capped,
            Reason:                  $"Compacted {filtered.Count} candidate(s) into {clusters.Count} cluster(s); top cluster has {capped[0].RenderCount} renders across {capped[0].DistinctScriptCount} distinct script(s); est total savings={totalSavings}ms.");
    }
}
