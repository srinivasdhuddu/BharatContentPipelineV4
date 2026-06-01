// ============================================================================
// ConsensusBuilder — Innovation 5.9bi
// ============================================================================
// 83RD FUSION. The CONSENSUS axis. Given a set of ranked ballots
// (each: voter name + ordered list of candidates from most-preferred to
// least-preferred), aggregate using the Borda count:
//
//   With k candidates per ballot, the i-th-ranked candidate (0-based)
//   scores k - 1 - i points. A candidate omitted from a ballot scores 0.
//
// Reports the winner (max total Borda; tie-break by name asc), per-
// candidate totals ranked desc, and ballot count.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RankedBallot(string Voter, IReadOnlyList<string> Ranking)
{
    public string Voter { get; } = string.IsNullOrWhiteSpace(Voter)
        ? throw new ArgumentException("Voter required.", nameof(Voter))
        : Voter;
    public IReadOnlyList<string> Ranking { get; } = Validate(Ranking);

    private static IReadOnlyList<string> Validate(IReadOnlyList<string> ranking)
    {
        ArgumentNullException.ThrowIfNull(ranking);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in ranking)
        {
            if (string.IsNullOrWhiteSpace(c))
                throw new ArgumentException("Candidate name required.");
            if (!seen.Add(c))
                throw new ArgumentException($"Duplicate candidate '{c}' in ranking.");
        }
        return ranking;
    }
}

public sealed record ConsensusRow(string Candidate, int Score, int Rank);

public sealed record ConsensusReport(
    int BallotCount,
    int CandidateCount,
    string? Winner,
    int WinnerScore,
    IReadOnlyList<ConsensusRow> Rows,
    string Reason);

public static class ConsensusBuilder
{
    private const string Ns = "VL.cog.consensus";

    public static ConsensusReport Build(IEnumerable<RankedBallot> ballots)
    {
        ArgumentNullException.ThrowIfNull(ballots);
        var arr = ballots.ToArray();

        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in arr)
        {
            int k = b.Ranking.Count;
            for (int i = 0; i < k; i++)
            {
                int pts = k - 1 - i;
                totals.TryGetValue(b.Ranking[i], out var cur);
                totals[b.Ranking[i]] = cur + pts;
            }
        }

        var rows = totals
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select((kv, i) => new ConsensusRow(kv.Key, kv.Value, i + 1))
            .ToList();

        string? winner = rows.Count == 0 ? null : rows[0].Candidate;
        int winScore = rows.Count == 0 ? 0 : rows[0].Score;

        string reason = winner is null
            ? $"{Ns}: no ballots; no consensus."
            : $"{Ns}: Borda over {arr.Length} ballot(s) and {rows.Count} candidate(s); winner={winner} at score={winScore}.";

        return new ConsensusReport(arr.Length, rows.Count, winner, winScore, rows, reason);
    }
}
