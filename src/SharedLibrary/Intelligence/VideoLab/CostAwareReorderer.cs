// ============================================================================
// CostAwareReorderer — Innovation 5.9r
// ============================================================================
// 40TH FUSION. The COST-AWARE SCHEDULING axis. Given a list of named
// jobs each annotated with `value` and `costMs`, reorder them by
// descending value-per-cost-ms ratio so the cheapest unit-of-value runs
// first. Jobs with cost <= 0 fall back to value-only ranking but are
// placed before any positive-cost job at equal value.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CostAwareJob(string Name, double Value, long CostMs);

public sealed record CostAwareRow(
    string Name,
    double Value,
    long CostMs,
    double ValuePerCostMs,
    int Rank);

public sealed record CostAwareReorderReport(
    IReadOnlyList<CostAwareRow> Ordered,
    int JobCount,
    string Reason);

public static class CostAwareReorderer
{
    private const string Ns = "VL.cog.cost-reorder";

    public static CostAwareReorderReport Reorder(IReadOnlyList<CostAwareJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        if (jobs.Count == 0)
        {
            return new CostAwareReorderReport(
                Ordered: Array.Empty<CostAwareRow>(),
                JobCount: 0,
                Reason: $"{Ns}: empty input.");
        }

        var rows = new List<(string Name, double Value, long Cost, double Ratio, bool Free)>(jobs.Count);
        foreach (var j in jobs)
        {
            if (j is null) throw new ArgumentException("Job is null.", nameof(jobs));
            if (j.CostMs < 0) throw new ArgumentOutOfRangeException(nameof(jobs));
            var free = j.CostMs == 0;
            var ratio = free ? double.PositiveInfinity : j.Value / j.CostMs;
            rows.Add((j.Name ?? string.Empty, j.Value, j.CostMs, ratio, free));
        }

        var ordered = rows
            .OrderByDescending(r => r.Ratio)
            .ThenByDescending(r => r.Value)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select((r, idx) => new CostAwareRow(
                r.Name, r.Value, r.Cost,
                ValuePerCostMs: r.Free ? 0 : r.Ratio,
                Rank: idx))
            .ToArray();

        return new CostAwareReorderReport(
            Ordered: ordered,
            JobCount: ordered.Length,
            Reason: $"{Ns}: reordered {ordered.Length} job(s) by value-per-cost-ms.");
    }
}
