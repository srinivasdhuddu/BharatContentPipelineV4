// ============================================================================
// RevivalCandidateRanker — Innovation 5.9bx
// ============================================================================
// 98TH FUSION. The REVIVAL axis. Given a list of dormant entities each
// with a historical lifetime value (LtvUsd), a relapse probability
// (Probability ∈ [0,1]) once a revival nudge is sent, and a per-nudge
// outreach cost (CostUsd ≥ 0), rank by expected revival uplift:
//
//   ev_i = probability_i * ltv_i - cost_i
//
// Reports rows sorted by ev desc with stable Id asc tie-break, plus
// candidate count and number of profitable rows (ev > 0).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RevivalCandidate(string Id, double LtvUsd, double Probability, double CostUsd)
{
    public string Id { get; } = Validate(Id, LtvUsd, Probability, CostUsd);

    private static string Validate(string id, double ltv, double p, double cost)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id required.", nameof(id));
        if (ltv < 0)
            throw new ArgumentOutOfRangeException(nameof(ltv), "LtvUsd must be >= 0.");
        if (p < 0 || p > 1)
            throw new ArgumentOutOfRangeException(nameof(p), "Probability must be in [0,1].");
        if (cost < 0)
            throw new ArgumentOutOfRangeException(nameof(cost), "CostUsd must be >= 0.");
        return id;
    }
}

public sealed record RevivalRow(string Id, double Ltv, double Probability, double Cost, double ExpectedValue, int Rank);

public sealed record RevivalReport(
    int CandidateCount,
    int ProfitableCount,
    double TotalExpectedValue,
    string? TopCandidate,
    IReadOnlyList<RevivalRow> Rows,
    string Reason);

public static class RevivalCandidateRanker
{
    private const string Ns = "VL.cog.revival";

    public static RevivalReport Rank(IEnumerable<RevivalCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var arr = candidates.ToArray();

        if (arr.Length == 0)
        {
            return new RevivalReport(0, 0, 0, null, Array.Empty<RevivalRow>(),
                $"{Ns}: no candidates to rank.");
        }

        var rows = arr
            .Select(c => new { c.Id, c.LtvUsd, c.Probability, c.CostUsd, Ev = c.Probability * c.LtvUsd - c.CostUsd })
            .OrderByDescending(x => x.Ev)
            .ThenBy(x => x.Id, StringComparer.Ordinal)
            .Select((x, i) => new RevivalRow(x.Id, x.LtvUsd, x.Probability, x.CostUsd, x.Ev, i + 1))
            .ToList();

        int profitable = rows.Count(r => r.ExpectedValue > 0);
        double totalEv = rows.Sum(r => r.ExpectedValue);
        string top = rows[0].Id;

        string reason = $"{Ns}: ranked {arr.Length} candidate(s); profitable={profitable}, totalEV={totalEv:F2}, top={top}.";
        return new RevivalReport(arr.Length, profitable, totalEv, top, rows, reason);
    }
}
