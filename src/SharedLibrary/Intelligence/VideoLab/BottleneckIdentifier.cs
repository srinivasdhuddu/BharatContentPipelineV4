// ============================================================================
// BottleneckIdentifier — Innovation 5.9ay
// ============================================================================
// 73RD FUSION. The BOTTLENECK axis. Given a set of pipeline stages each
// with a positive throughput capacity (units per time) and an offered
// load, identify the bottleneck — the stage with the highest utilisation
// = load / capacity. The system throughput is the minimum capacity along
// the chain (assuming series flow).
//
// Reports utilisation per stage, the bottleneck name, system throughput,
// and headroom = (1 - utilisation) of the bottleneck.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record StageMetric(string Name, double Capacity, double Load)
{
    public string Name { get; } = Validate(Name, Capacity, Load);

    private static string Validate(string name, double capacity, double load)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(capacity > 0))
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be > 0.");
        if (!(load >= 0))
            throw new ArgumentOutOfRangeException(nameof(load), "Load must be >= 0.");
        return name;
    }
}

public sealed record StageRow(string Name, double Capacity, double Load, double Utilisation, int Rank);

public sealed record BottleneckIdReport(
    int StageCount,
    string? BottleneckName,
    double BottleneckUtilisation,
    double SystemThroughput,
    double Headroom,
    IReadOnlyList<StageRow> Rows,
    string Reason);

public static class BottleneckIdentifier
{
    private const string Ns = "VL.cog.bottleneck";

    public static BottleneckIdReport Identify(IEnumerable<StageMetric> stages)
    {
        ArgumentNullException.ThrowIfNull(stages);
        var arr = stages.ToArray();

        var rows = arr
            .Select(s => new { s, util = s.Load / s.Capacity })
            .OrderByDescending(x => x.util)
            .ThenBy(x => x.s.Name, StringComparer.Ordinal)
            .Select((x, i) => new StageRow(x.s.Name, x.s.Capacity, x.s.Load, x.util, i + 1))
            .ToList();

        string? name = rows.Count == 0 ? null : rows[0].Name;
        double util = rows.Count == 0 ? 0 : rows[0].Utilisation;
        double headroom = name is null ? 0 : Math.Max(0, 1 - util);
        double systemThroughput = rows.Count == 0 ? 0 : arr.Min(s => s.Capacity);

        string reason = name is null
            ? $"{Ns}: no stages."
            : $"{Ns}: scanned {arr.Length} stage(s); bottleneck={name} at utilisation={util:F3}, headroom={headroom:F3}, systemThroughput={systemThroughput:F3}.";

        return new BottleneckIdReport(arr.Length, name, util, systemThroughput, headroom, rows, reason);
    }
}
