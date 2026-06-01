// VL.cog.bottleneck — Innovation 5.4: pipeline-stage bottleneck detector.
//
// The platform pipes every job through a sequence of stages: script
// generation, translation, voice synthesis, scene generation, asset
// factory, render, encoding, upload. Operators can SEE that throughput
// has dropped this week, but they don't know WHICH stage is the
// current critical-path bottleneck. This planner mines stage-timing
// telemetry samples and surfaces three orthogonal lenses + a single
// identified bottleneck.
//
// THREE RANKING LENSES:
//
//   1. RANK BY MEAN — the "typical experience" ranking. A stage
//      whose mean is consistently slow always shows here.
//
//   2. RANK BY P95 — the "tail behaviour" ranking. A stage whose
//      mean is fast but whose worst-case is catastrophic shows here.
//      This is the SLA-relevant view.
//
//   3. RANK BY TOTAL IMPACT — sum of ms across ALL samples in the
//      window. This is the "share of wall-clock budget" ranking,
//      which a stage with high frequency × moderate cost can win
//      even if its mean and P95 are middling. Total-impact
//      ranking is what BottleneckThresholdShare gates against.
//
// IDENTIFIED BOTTLENECK = top-impact stage whose ShareOfTotal
// crosses BottleneckThresholdShare (default 30%). If no stage
// crosses, IdentifiedBottleneck is null and the queue is balanced.
//
// Locked properties:
//
//   1. PURE — same samples + clock + policy → byte-equal report.
//   2. NO I/O, NO DI, NO DB.
//   3. Recency window filters stale-and-future timing samples.
//   4. Stages below MinSamplesPerStage are EXCLUDED entirely
//      (a 1-sample stage has no statistically meaningful P95).
//   5. ShareOfTotal sums to ~1.0 across included stages (within
//      floating-point epsilon).
//   6. Quantiles use the standard nearest-rank method on the
//      sorted ascending duration list.
//   7. DETERMINISTIC ranking — primary metric desc, ties → Stage
//      name ordinal asc.
//   8. Empty / no-stage-cleared-threshold → Empty report with a
//      diagnostic Reason string.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One stage-timing telemetry row: how long stage X took on job Y at time T.</summary>
public sealed record StageTimingSample(
    Guid JobId,
    string Stage,
    long DurationMs,
    DateTimeOffset RecordedAtUtc);

/// <summary>Per-stage descriptive statistics inside the analysis window.</summary>
public sealed record StageStatistics(
    string Stage,
    int SampleCount,
    double MeanMs,
    long P50Ms,
    long P95Ms,
    long P99Ms,
    long MaxMs,
    long TotalMs,
    double ShareOfTotal);

/// <summary>Tunable policy.</summary>
public sealed record BottleneckPolicy(
    /// <summary>Window over which to mine samples. Default 24 hours.</summary>
    TimeSpan? LookbackWindow = null,
    /// <summary>Minimum samples required for a stage to be included. Default 5.</summary>
    int MinSamplesPerStage = 5,
    /// <summary>Share-of-total-impact threshold for IdentifiedBottleneck. Default 0.30.</summary>
    double BottleneckThresholdShare = 0.30);

/// <summary>Final report.</summary>
public sealed record BottleneckReport(
    DateTimeOffset WindowStart,
    DateTimeOffset WindowEnd,
    int TotalSamples,
    IReadOnlyDictionary<string, StageStatistics> Statistics,
    IReadOnlyList<StageStatistics> RankedByMean,
    IReadOnlyList<StageStatistics> RankedByP95,
    IReadOnlyList<StageStatistics> RankedByTotalImpact,
    string? IdentifiedBottleneck,
    string Reason)
{
    public static BottleneckReport Empty(DateTimeOffset start, DateTimeOffset end, string reason) => new(
        WindowStart:           start,
        WindowEnd:             end,
        TotalSamples:          0,
        Statistics:            new Dictionary<string, StageStatistics>(StringComparer.Ordinal),
        RankedByMean:          Array.Empty<StageStatistics>(),
        RankedByP95:           Array.Empty<StageStatistics>(),
        RankedByTotalImpact:   Array.Empty<StageStatistics>(),
        IdentifiedBottleneck:  null,
        Reason:                reason);
}

/// <summary>Pure pipeline-stage bottleneck detector.</summary>
public static class PipelineBottleneckDetector
{
    public static BottleneckReport Detect(
        IEnumerable<StageTimingSample> samples,
        DateTimeOffset nowUtc,
        BottleneckPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var p = policy ?? new BottleneckPolicy();
        if (p.LookbackWindow.HasValue && p.LookbackWindow.Value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(policy), "LookbackWindow must be > 0.");
        if (p.MinSamplesPerStage < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "MinSamplesPerStage must be ≥ 1.");
        if (p.BottleneckThresholdShare < 0 || p.BottleneckThresholdShare > 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "BottleneckThresholdShare must be in [0, 1].");

        var window = p.LookbackWindow ?? TimeSpan.FromHours(24);
        var windowStart = nowUtc - window;

        var inWindow = samples
            .Where(s => s is not null
                        && !string.IsNullOrWhiteSpace(s.Stage)
                        && s.DurationMs > 0
                        && s.RecordedAtUtc >= windowStart
                        && s.RecordedAtUtc <= nowUtc)
            .ToList();

        if (inWindow.Count == 0)
            return BottleneckReport.Empty(windowStart, nowUtc, "No timing samples in lookback window.");

        // Group by stage
        var byStage = inWindow
            .GroupBy(s => s.Stage, StringComparer.Ordinal)
            .Where(g => g.Count() >= p.MinSamplesPerStage)
            .ToList();

        if (byStage.Count == 0)
            return BottleneckReport.Empty(windowStart, nowUtc,
                $"No stage cleared MinSamplesPerStage={p.MinSamplesPerStage}.");

        // Compute total ms across all included stages for ShareOfTotal denominator
        long grandTotalMs = byStage.Sum(g => g.Sum(s => s.DurationMs));
        var denom = (double)Math.Max(grandTotalMs, 1);

        var statsByStage = new Dictionary<string, StageStatistics>(StringComparer.Ordinal);
        foreach (var group in byStage)
        {
            var sorted = group.Select(s => s.DurationMs).OrderBy(x => x).ToArray();
            var n      = sorted.Length;
            var totalMs = sorted.Sum();
            var meanMs  = (double)totalMs / n;

            statsByStage[group.Key] = new StageStatistics(
                Stage:        group.Key,
                SampleCount:  n,
                MeanMs:       meanMs,
                P50Ms:        Quantile(sorted, 0.50),
                P95Ms:        Quantile(sorted, 0.95),
                P99Ms:        Quantile(sorted, 0.99),
                MaxMs:        sorted[^1],
                TotalMs:      totalMs,
                ShareOfTotal: totalMs / denom);
        }

        var allStats = statsByStage.Values.ToList();

        var rankedByMean = allStats
            .OrderByDescending(s => s.MeanMs)
            .ThenBy(s => s.Stage, StringComparer.Ordinal)
            .ToList();
        var rankedByP95 = allStats
            .OrderByDescending(s => s.P95Ms)
            .ThenBy(s => s.Stage, StringComparer.Ordinal)
            .ToList();
        var rankedByImpact = allStats
            .OrderByDescending(s => s.ShareOfTotal)
            .ThenBy(s => s.Stage, StringComparer.Ordinal)
            .ToList();

        // Identified bottleneck = top-impact stage whose share crosses the threshold
        var top = rankedByImpact[0];
        string? identified = top.ShareOfTotal >= p.BottleneckThresholdShare ? top.Stage : null;

        var reason = identified is null
            ? $"No stage crossed BottleneckThresholdShare={p.BottleneckThresholdShare:0.##}; top is '{top.Stage}' at {top.ShareOfTotal:0.##}."
            : $"'{identified}' consumed {top.ShareOfTotal:0.##} of total wall-clock — bottleneck.";

        return new BottleneckReport(
            WindowStart:          windowStart,
            WindowEnd:            nowUtc,
            TotalSamples:         inWindow.Count,
            Statistics:           statsByStage,
            RankedByMean:         rankedByMean,
            RankedByP95:          rankedByP95,
            RankedByTotalImpact:  rankedByImpact,
            IdentifiedBottleneck: identified,
            Reason:               reason);
    }

    /// <summary>Nearest-rank quantile on an ascending-sorted array. Index = ceil(q × n) - 1, clamped.</summary>
    private static long Quantile(long[] sortedAsc, double q)
    {
        if (sortedAsc.Length == 0) return 0;
        var idx = (int)Math.Ceiling(q * sortedAsc.Length) - 1;
        if (idx < 0) idx = 0;
        if (idx >= sortedAsc.Length) idx = sortedAsc.Length - 1;
        return sortedAsc[idx];
    }
}
