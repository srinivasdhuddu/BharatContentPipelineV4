using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LockEvent(string Resource, string Holder, double WaitMs, double HoldMs)
{
    public string Resource { get; } = string.IsNullOrWhiteSpace(Resource)
        ? throw new ArgumentException("Resource required.", nameof(Resource)) : Resource;
    public string Holder { get; } = string.IsNullOrWhiteSpace(Holder)
        ? throw new ArgumentException("Holder required.", nameof(Holder)) : Holder;
    public double WaitMs { get; } = (!double.IsFinite(WaitMs) || WaitMs < 0)
        ? throw new ArgumentOutOfRangeException(nameof(WaitMs), "WaitMs must be finite >= 0.") : WaitMs;
    public double HoldMs { get; } = (!double.IsFinite(HoldMs) || HoldMs < 0)
        ? throw new ArgumentOutOfRangeException(nameof(HoldMs), "HoldMs must be finite >= 0.") : HoldMs;
}

public sealed record LockContentionRow(
    string Resource,
    int Acquisitions,
    double TotalHoldMs,
    double TotalWaitMs,
    double MeanWaitMs,
    double WaitToHoldRatio);

public sealed record LockContentionReport(
    int EventCount,
    int ResourceCount,
    string HottestResource,
    double TotalWaitMs,
    double TotalHoldMs,
    IReadOnlyList<LockContentionRow> Rows,
    string Reason);

public static class LockContentionAnalyzer
{
    private const string Ns = "VL.cog.lockcontention";

    public static LockContentionReport Analyze(IReadOnlyList<LockEvent> events)
    {
        if (events is null) throw new ArgumentNullException(nameof(events));
        if (events.Count == 0)
            throw new ArgumentException("At least 1 event required.", nameof(events));

        // Aggregate per-resource. wait/hold ratio surfaces resources whose contention
        // dominates useful work — high ratio → other holders are blocking the queue.
        var groups = events.GroupBy(e => e.Resource, StringComparer.Ordinal).ToArray();
        var rows = new List<LockContentionRow>(groups.Length);
        double totalWait = 0, totalHold = 0;
        foreach (var g in groups)
        {
            var n = g.Count();
            var hold = g.Sum(e => e.HoldMs);
            var wait = g.Sum(e => e.WaitMs);
            var meanWait = wait / n;
            var ratio = hold > 0 ? wait / hold : (wait > 0 ? double.PositiveInfinity : 0.0);
            rows.Add(new LockContentionRow(g.Key, n, hold, wait, meanWait, ratio));
            totalWait += wait;
            totalHold += hold;
        }

        var ordered = rows
            .OrderByDescending(r => r.TotalWaitMs)
            .ThenBy(r => r.Resource, StringComparer.Ordinal)
            .ToArray();
        var hottest = ordered[0].Resource;

        return new LockContentionReport(
            events.Count,
            groups.Length,
            hottest,
            totalWait,
            totalHold,
            ordered,
            $"{Ns}: hottest={hottest}, totalWait={totalWait:F2}ms");
    }
}
