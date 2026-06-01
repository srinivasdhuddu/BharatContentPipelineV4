// ============================================================================
// BinPackPlanner — Innovation 5.9at
// ============================================================================
// 68TH FUSION. The BIN-PACK axis. Given a set of items with positive
// size and a fixed bin capacity, project an assignment using First Fit
// Decreasing (FFD): sort items by size descending and place each item
// in the first bin that has remaining capacity; if none, open a new bin.
//
// Items larger than the capacity are rejected (oversize) and reported
// separately rather than failing the whole projection.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PackItem(string Name, double Size)
{
    public string Name { get; } = Validate(Name, Size);

    private static string Validate(string name, double size)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(size > 0))
            throw new ArgumentOutOfRangeException(nameof(size), "Size must be > 0.");
        return name;
    }
}

public sealed record PackedItem(string Name, double Size, int BinIndex);

public sealed record PackBin(int Index, double Used, double Remaining, IReadOnlyList<string> ItemNames);

public sealed record BinPackReport(
    double Capacity,
    int ItemCount,
    int BinCount,
    double UtilisationRatio,
    IReadOnlyList<PackBin> Bins,
    IReadOnlyList<PackedItem> Placements,
    IReadOnlyList<string> Oversize,
    string Reason);

public static class BinPackPlanner
{
    private const string Ns = "VL.cog.binpack";

    public static BinPackReport Plan(double capacity, IEnumerable<PackItem> items)
    {
        if (!(capacity > 0))
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be > 0.");
        ArgumentNullException.ThrowIfNull(items);

        var sorted = items
            .OrderByDescending(i => i.Size)
            .ThenBy(i => i.Name, StringComparer.Ordinal)
            .ToArray();

        var binsRemaining = new List<double>();
        var binsItems = new List<List<string>>();
        var placements = new List<PackedItem>();
        var oversize = new List<string>();

        foreach (var item in sorted)
        {
            if (item.Size > capacity)
            {
                oversize.Add(item.Name);
                continue;
            }

            int placed = -1;
            for (int b = 0; b < binsRemaining.Count; b++)
            {
                if (binsRemaining[b] >= item.Size)
                {
                    binsRemaining[b] -= item.Size;
                    binsItems[b].Add(item.Name);
                    placed = b;
                    break;
                }
            }
            if (placed < 0)
            {
                binsRemaining.Add(capacity - item.Size);
                binsItems.Add(new List<string> { item.Name });
                placed = binsRemaining.Count - 1;
            }
            placements.Add(new PackedItem(item.Name, item.Size, placed));
        }

        var bins = new List<PackBin>(binsRemaining.Count);
        double totalUsed = 0;
        for (int b = 0; b < binsRemaining.Count; b++)
        {
            double used = capacity - binsRemaining[b];
            totalUsed += used;
            bins.Add(new PackBin(b, used, binsRemaining[b], binsItems[b]));
        }
        double util = bins.Count == 0 ? 0 : totalUsed / (bins.Count * capacity);

        string reason = $"{Ns}: FFD packed {placements.Count} item(s) into {bins.Count} bin(s) at capacity={capacity:F3}; utilisation={util:F3}; oversize={oversize.Count}.";
        return new BinPackReport(capacity, sorted.Length, bins.Count, util, bins, placements, oversize, reason);
    }
}
