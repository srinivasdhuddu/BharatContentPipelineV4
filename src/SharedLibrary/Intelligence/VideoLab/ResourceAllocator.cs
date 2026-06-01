// ============================================================================
// ResourceAllocator — Innovation 5.9av
// ============================================================================
// 70TH FUSION. The ALLOCATE axis. Given a fixed pool capacity and a set
// of demands (each with a positive demand size and an optional cap),
// project a proportional fair-share allocation.
//
// Algorithm — water-filling with caps:
//   1. Each demand gets share = capacity * demand / sum(demands).
//   2. If share > cap, clip to cap and redistribute the surplus
//      proportionally among the uncapped demands. Iterate until stable
//      or no uncapped demands remain.
//   3. Total allocated never exceeds capacity; unused capacity = slack.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ResourceDemand(string Name, double Demand, double Cap)
{
    public string Name { get; } = Validate(Name, Demand, Cap);

    private static string Validate(string name, double demand, double cap)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(demand > 0))
            throw new ArgumentOutOfRangeException(nameof(demand), "Demand must be > 0.");
        if (!(cap >= 0))
            throw new ArgumentOutOfRangeException(nameof(cap), "Cap must be >= 0.");
        return name;
    }
}

public sealed record AllocationRow(string Name, double Demand, double Cap, double Allocated, double Unmet, bool Capped);

public sealed record AllocationReport(
    double Capacity,
    int DemandCount,
    double TotalAllocated,
    double Slack,
    double TotalUnmet,
    IReadOnlyList<AllocationRow> Rows,
    string Reason);

public static class ResourceAllocator
{
    private const string Ns = "VL.cog.allocate";

    public static AllocationReport Allocate(double capacity, IEnumerable<ResourceDemand> demands)
    {
        if (!(capacity >= 0))
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be >= 0.");
        ArgumentNullException.ThrowIfNull(demands);

        var arr = demands.ToArray();
        var allocated = new double[arr.Length];
        var capped = new bool[arr.Length];

        double remaining = capacity;
        // up to N+1 iterations is enough to settle
        for (int iter = 0; iter <= arr.Length; iter++)
        {
            double sumOpen = 0;
            for (int i = 0; i < arr.Length; i++)
                if (!capped[i]) sumOpen += arr[i].Demand;
            if (sumOpen <= 0 || remaining <= 0) break;

            bool changed = false;
            double consumed = 0;
            for (int i = 0; i < arr.Length; i++)
            {
                if (capped[i]) continue;
                double share = remaining * arr[i].Demand / sumOpen;
                double headroom = arr[i].Cap - allocated[i];
                if (share >= headroom)
                {
                    allocated[i] = arr[i].Cap;
                    capped[i] = true;
                    consumed += headroom;
                    changed = true;
                }
                else
                {
                    allocated[i] += share;
                    consumed += share;
                }
            }
            remaining -= consumed;
            if (!changed) break;
        }

        var rows = new List<AllocationRow>(arr.Length);
        double total = 0;
        double totalUnmet = 0;
        for (int i = 0; i < arr.Length; i++)
        {
            double a = Math.Min(allocated[i], arr[i].Cap);
            double unmet = Math.Max(0, arr[i].Demand - a);
            rows.Add(new AllocationRow(arr[i].Name, arr[i].Demand, arr[i].Cap, a, unmet, capped[i]));
            total += a;
            totalUnmet += unmet;
        }
        double slack = Math.Max(0, capacity - total);

        string reason = $"{Ns}: water-fill over {arr.Length} demand(s) at capacity={capacity:F3}; allocated={total:F3}, slack={slack:F3}, unmet={totalUnmet:F3}.";
        return new AllocationReport(capacity, arr.Length, total, slack, totalUnmet, rows, reason);
    }
}
