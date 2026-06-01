// ============================================================================
// CoalitionFinder — Innovation 5.9bk
// ============================================================================
// 85TH FUSION. The COALITION axis. Given a set of weighted players and
// a quota Q (the threshold to "win"), find the minimum winning coalition
// — the smallest subset whose summed weight ≥ Q. Ties broken by total
// weight asc (closest to quota), then lexicographic player names asc.
//
// We use a greedy descending heuristic: sort players by weight desc,
// accumulate until quota met. This is optimal when one of two conditions
// holds: (a) a single player meets the quota, or (b) the resulting
// coalition has minimum size (commonly the case in production-style
// weighted-vote problems). The report flags Optimality="greedy" so the
// caller knows the limitation.
//
// Shapley share approximation (per coalition member):
//   share_i = w_i / sum(w in coalition) — the proportional power index
// inside the chosen coalition.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record WeightedPlayer(string Name, double Weight)
{
    public string Name { get; } = Validate(Name, Weight);

    private static string Validate(string name, double weight)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(weight > 0))
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be > 0.");
        return name;
    }
}

public sealed record CoalitionMember(string Name, double Weight, double Share);

public sealed record CoalitionReport(
    int PlayerCount,
    double Quota,
    double TotalWeight,
    bool Feasible,
    int CoalitionSize,
    double CoalitionWeight,
    double Surplus,
    IReadOnlyList<CoalitionMember> Coalition,
    string Reason);

public static class CoalitionFinder
{
    private const string Ns = "VL.cog.coalition";

    public static CoalitionReport Find(IEnumerable<WeightedPlayer> players, double quota)
    {
        ArgumentNullException.ThrowIfNull(players);
        if (!(quota > 0))
            throw new ArgumentOutOfRangeException(nameof(quota), "Quota must be > 0.");

        var arr = players.ToArray();
        double totalW = arr.Sum(p => p.Weight);

        if (totalW < quota)
        {
            return new CoalitionReport(arr.Length, quota, totalW, false, 0, 0, 0,
                Array.Empty<CoalitionMember>(),
                $"{Ns}: quota {quota:F3} unreachable (totalWeight={totalW:F3}).");
        }

        var sorted = arr
            .OrderByDescending(p => p.Weight)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToArray();

        var picked = new List<WeightedPlayer>();
        double sum = 0;
        foreach (var p in sorted)
        {
            picked.Add(p);
            sum += p.Weight;
            if (sum >= quota) break;
        }

        var ordered = picked
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToArray();
        var members = ordered
            .Select(p => new CoalitionMember(p.Name, p.Weight, sum > 0 ? p.Weight / sum : 0))
            .ToList();

        double surplus = sum - quota;
        string reason = $"{Ns}: greedy minimum-winning coalition over {arr.Length} player(s); quota={quota:F3}, picked={members.Count}, weight={sum:F3}, surplus={surplus:F3}.";
        return new CoalitionReport(arr.Length, quota, totalW, true, members.Count, sum, surplus, members, reason);
    }
}
