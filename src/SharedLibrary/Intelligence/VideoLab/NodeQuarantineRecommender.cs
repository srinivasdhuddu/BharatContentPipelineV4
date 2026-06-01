// ============================================================================
// NodeQuarantineRecommender — Innovation 5.9u
// ============================================================================
// 43RD FUSION. 1ST RESILIENCE primitive. Given per-node health stats
// (recent failure count and total job count), recommend which nodes to
// quarantine based on a tunable failure-rate threshold.
//
// failureRate = failures / max(1, jobs).
// node is quarantined when failureRate >= QuarantineThreshold AND
// jobs >= MinSampleSize (avoid false-positive on tiny samples).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NodeHealthSample(string NodeId, int FailureCount, int JobCount)
{
    public int FailureCount { get; init; } = FailureCount >= 0
        ? FailureCount
        : throw new ArgumentOutOfRangeException(nameof(FailureCount));

    public int JobCount { get; init; } = JobCount >= 0
        ? JobCount
        : throw new ArgumentOutOfRangeException(nameof(JobCount));
}

public sealed record QuarantinePolicy(
    double QuarantineThreshold = 0.25,
    int MinSampleSize = 5)
{
    public static QuarantinePolicy Default { get; } = new();

    public double QuarantineThreshold { get; init; } = QuarantineThreshold is > 0 and <= 1
        ? QuarantineThreshold
        : throw new ArgumentOutOfRangeException(nameof(QuarantineThreshold));

    public int MinSampleSize { get; init; } = MinSampleSize >= 1
        ? MinSampleSize
        : throw new ArgumentOutOfRangeException(nameof(MinSampleSize));
}

public sealed record QuarantineRow(string NodeId, double FailureRate, int JobCount, bool Quarantine);

public sealed record QuarantineReport(
    IReadOnlyList<QuarantineRow> Rows,
    IReadOnlyList<string> QuarantinedNodes,
    int NodeCount,
    string Reason,
    QuarantinePolicy AppliedPolicy);

public static class NodeQuarantineRecommender
{
    private const string Ns = "VL.cog.quarantine";

    public static QuarantineReport Recommend(
        IReadOnlyList<NodeHealthSample> samples,
        QuarantinePolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var p = policy ?? QuarantinePolicy.Default;

        var rows = new List<QuarantineRow>(samples.Count);
        foreach (var s in samples)
        {
            if (s is null) throw new ArgumentException("Sample is null.", nameof(samples));
            var rate = s.JobCount == 0 ? 0 : (double)s.FailureCount / s.JobCount;
            var quarantine = s.JobCount >= p.MinSampleSize && rate >= p.QuarantineThreshold;
            rows.Add(new QuarantineRow(s.NodeId ?? string.Empty, rate, s.JobCount, quarantine));
        }

        var ordered = rows
            .OrderByDescending(r => r.Quarantine)
            .ThenByDescending(r => r.FailureRate)
            .ThenBy(r => r.NodeId, StringComparer.Ordinal)
            .ToArray();

        var quarantined = ordered
            .Where(r => r.Quarantine)
            .Select(r => r.NodeId)
            .ToArray();

        return new QuarantineReport(
            Rows: ordered,
            QuarantinedNodes: quarantined,
            NodeCount: ordered.Length,
            Reason: $"{Ns}: {quarantined.Length}/{ordered.Length} node(s) flagged at threshold={p.QuarantineThreshold:0.00}.",
            AppliedPolicy: p);
    }
}
