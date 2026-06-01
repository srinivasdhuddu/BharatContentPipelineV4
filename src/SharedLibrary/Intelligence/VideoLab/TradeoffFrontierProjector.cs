// ============================================================================
// TradeoffFrontierProjector — Innovation 5.9au
// ============================================================================
// 69TH FUSION. The TRADEOFF axis. Given a set of candidates each scored
// on two metrics — Benefit (maximise) and Cost (minimise) — project the
// Pareto frontier: candidates not dominated by any other.
//
// Candidate A dominates B iff:
//   A.Benefit >= B.Benefit AND A.Cost <= B.Cost AND
//   (A.Benefit > B.Benefit OR A.Cost < B.Cost).
//
// Frontier returned ordered by Cost asc, then Benefit desc, then Name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record TradeoffCandidate(string Name, double Benefit, double Cost)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("Name required.", nameof(Name))
        : Name;
}

public sealed record FrontierPoint(string Name, double Benefit, double Cost, bool OnFrontier, int Rank);

public sealed record TradeoffFrontierReport(
    int CandidateCount,
    int FrontierCount,
    IReadOnlyList<FrontierPoint> Points,
    IReadOnlyList<FrontierPoint> Frontier,
    string Reason);

public static class TradeoffFrontierProjector
{
    private const string Ns = "VL.cog.tradeoff";

    public static TradeoffFrontierReport Project(IEnumerable<TradeoffCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var arr = candidates.ToArray();

        var allPoints = new List<FrontierPoint>(arr.Length);
        var frontierOnly = new List<FrontierPoint>();

        foreach (var c in arr)
        {
            bool dominated = arr.Any(o =>
                !ReferenceEquals(o, c) &&
                o.Benefit >= c.Benefit && o.Cost <= c.Cost &&
                (o.Benefit > c.Benefit || o.Cost < c.Cost));
            allPoints.Add(new FrontierPoint(c.Name, c.Benefit, c.Cost, !dominated, 0));
        }

        var orderedFrontier = allPoints
            .Where(p => p.OnFrontier)
            .OrderBy(p => p.Cost)
            .ThenByDescending(p => p.Benefit)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .Select((p, i) => p with { Rank = i + 1 })
            .ToList();

        // re-emit allPoints with frontier ranks merged in
        var rankByName = orderedFrontier.ToDictionary(p => p.Name, p => p.Rank, StringComparer.Ordinal);
        var emitted = allPoints
            .Select(p => p.OnFrontier ? p with { Rank = rankByName[p.Name] } : p)
            .OrderBy(p => p.Cost)
            .ThenByDescending(p => p.Benefit)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToList();

        frontierOnly.AddRange(orderedFrontier);

        string reason = $"{Ns}: scanned {arr.Length} candidate(s); frontier size={frontierOnly.Count}.";
        return new TradeoffFrontierReport(arr.Length, frontierOnly.Count, emitted, frontierOnly, reason);
    }
}
