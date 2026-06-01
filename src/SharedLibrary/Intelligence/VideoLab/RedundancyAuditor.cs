// ============================================================================
// RedundancyAuditor — Innovation 5.9bo
// ============================================================================
// 89TH FUSION. The REDUNDANCY axis. Given a list of components, each
// with a capacity contribution and an indicator of whether it is
// currently active, plus a demand floor, project N–k contingency
// survivability:
//
//   For k = 0..maxK, pick the k highest-capacity active components to
//   "drop"; the surviving capacity must remain >= demand. Report the
//   maximum k where survival still holds.
//
// Reports per-k row (k, droppedCapacity, survivingCapacity, survives),
// plus the maxSurvivableK and headroom = totalActive - demand.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RedundancyComponent(string Name, double Capacity, bool Active)
{
    public string Name { get; } = Validate(Name, Capacity);

    private static string Validate(string name, double cap)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (cap < 0)
            throw new ArgumentOutOfRangeException(nameof(cap), "Capacity must be >= 0.");
        return name;
    }
}

public sealed record RedundancyRow(int K, double DroppedCapacity, double SurvivingCapacity, bool Survives);

public sealed record RedundancyReport(
    int ComponentCount,
    int ActiveCount,
    double TotalActiveCapacity,
    double Demand,
    double Headroom,
    int MaxSurvivableK,
    IReadOnlyList<RedundancyRow> Rows,
    string Reason);

public static class RedundancyAuditor
{
    private const string Ns = "VL.cog.redundancy";

    public static RedundancyReport Audit(IEnumerable<RedundancyComponent> components, double demand, int maxK = 3)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (demand < 0)
            throw new ArgumentOutOfRangeException(nameof(demand), "Demand must be >= 0.");
        if (maxK < 0)
            throw new ArgumentOutOfRangeException(nameof(maxK), "maxK must be >= 0.");

        var arr = components.ToArray();
        var active = arr.Where(c => c.Active).ToArray();
        double totalActive = active.Sum(c => c.Capacity);
        int kCap = Math.Min(maxK, active.Length);

        var sortedDesc = active.OrderByDescending(c => c.Capacity).ThenBy(c => c.Name, StringComparer.Ordinal).ToArray();

        var rows = new List<RedundancyRow>();
        int maxK_survive = -1;
        double cumulativeDropped = 0;
        for (int k = 0; k <= kCap; k++)
        {
            if (k > 0) cumulativeDropped += sortedDesc[k - 1].Capacity;
            double surviving = totalActive - cumulativeDropped;
            bool survives = surviving >= demand;
            rows.Add(new RedundancyRow(k, cumulativeDropped, surviving, survives));
            if (survives) maxK_survive = k;
        }

        double headroom = totalActive - demand;
        string reason = $"{Ns}: {arr.Length} component(s) ({active.Length} active, capacity={totalActive:F2}); demand={demand:F2}, headroom={headroom:F2}, maxSurvivableK={maxK_survive}.";
        return new RedundancyReport(arr.Length, active.Length, totalActive, demand, headroom, maxK_survive, rows, reason);
    }
}
