// VL.cog.savings — Innovation 4.6: Savings Telemetry Dashboard.
//
// All the short-circuit machinery (Innovation 4.2 → 4.5d) saves real
// render wall-clock time on every cache hit. This service exposes that
// saving as a single read-only aggregate so operators / the UI can see
// the cumulative ROI of the cinematic-DNA cache.
//
// Per-row savings = ActualWallTimeMs * HitCount
//   (each hit replaced one full render of that creative DNA)
//
// The pure formatter (FormatHumanReadable) lives here so tests don't
// need a database — it's the same function used by the EF impl.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Services;

/// <summary>One entry on the "top reused fingerprints" leaderboard.</summary>
public sealed record TopReusedFingerprint(
    string Fingerprint,
    Guid SourceJobId,
    UserRenderIntent Intent,
    int HitCount,
    long ActualWallTimeMs,
    long EstimatedSavingsMs,
    DateTimeOffset CompletedAtUtc);

/// <summary>Per-intent rollup of savings.</summary>
public sealed record IntentSavingsBreakdown(
    UserRenderIntent Intent,
    int Entries,
    int TotalHits,
    long TotalSavingsMs);

/// <summary>Aggregate render-savings summary at a point in time.</summary>
public sealed record RenderSavingsSummary(
    int TotalEntries,
    int TotalHits,
    long EstimatedTotalSavingsMs,
    string EstimatedTotalSavingsHumanReadable,
    IReadOnlyList<TopReusedFingerprint> TopReused,
    IReadOnlyList<IntentSavingsBreakdown> ByIntent,
    DateTimeOffset ComputedAtUtc)
{
    public static RenderSavingsSummary Empty(DateTimeOffset nowUtc) => new(
        TotalEntries:                       0,
        TotalHits:                          0,
        EstimatedTotalSavingsMs:            0,
        EstimatedTotalSavingsHumanReadable: FormatHumanReadable(0),
        TopReused:                          Array.Empty<TopReusedFingerprint>(),
        ByIntent:                           Array.Empty<IntentSavingsBreakdown>(),
        ComputedAtUtc:                      nowUtc);

    /// <summary>
    /// Pure formatter: 4_312_500 → "1h 11m 52s". Negative inputs clamp to 0.
    /// 0 → "0s". &lt;1s → "0s" (we don't surface sub-second savings).
    /// Hours show only when ≥1; minutes show when ≥1 OR hours&gt;0; seconds always shown.
    /// </summary>
    public static string FormatHumanReadable(long milliseconds)
    {
        if (milliseconds <= 0) return "0s";
        var totalSeconds = milliseconds / 1000;
        var hours = totalSeconds / 3600;
        var minutes = (totalSeconds % 3600) / 60;
        var seconds = totalSeconds % 60;

        if (hours > 0)   return $"{hours}h {minutes}m {seconds}s";
        if (minutes > 0) return $"{minutes}m {seconds}s";
        return $"{seconds}s";
    }
}

/// <summary>
/// Read-only aggregate over the RenderOutputCache table — surfaces total
/// savings, top-N most-reused fingerprints, and per-intent breakdown.
/// </summary>
public interface IRenderSavingsTelemetry
{
    /// <param name="topN">How many "top reused" rows to include (clamped to 1..100).</param>
    Task<RenderSavingsSummary> GetSummaryAsync(int topN = 10, CancellationToken ct = default);
}
