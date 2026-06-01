// ============================================================================
// EvidenceWeightAggregator — Innovation 5.9bs
// ============================================================================
// 93RD FUSION. The EVIDENCE-WEIGHT axis. Given a set of evidence
// observations (Source, Claim ∈ {-1,0,+1}, Weight ≥ 0, Reliability ∈
// [0,1]), aggregate the weighted, reliability-discounted vote toward a
// claim:
//
//   effective_w_i = weight_i × reliability_i
//   score        = Σ claim_i × effective_w_i   /   Σ effective_w_i
//
// score ∈ [-1, +1]. Verdict:
//   score >  +threshold → "supports"
//   score <  -threshold → "refutes"
//   else                 → "inconclusive"
//
// Reports total weight, score, verdict, per-source row.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Evidence(string Source, int Claim, double Weight, double Reliability)
{
    public string Source { get; } = Validate(Source, Claim, Weight, Reliability);

    private static string Validate(string source, int claim, double w, double r)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source required.", nameof(source));
        if (claim != -1 && claim != 0 && claim != 1)
            throw new ArgumentOutOfRangeException(nameof(claim), "Claim must be -1, 0 or +1.");
        if (w < 0)
            throw new ArgumentOutOfRangeException(nameof(w), "Weight must be >= 0.");
        if (r < 0 || r > 1)
            throw new ArgumentOutOfRangeException(nameof(r), "Reliability must be in [0,1].");
        return source;
    }
}

public sealed record EvidenceRow(string Source, int Claim, double Weight, double Reliability, double EffectiveWeight);

public sealed record EvidenceReport(
    int SourceCount,
    double TotalEffectiveWeight,
    double Score,
    string Verdict,
    double Threshold,
    IReadOnlyList<EvidenceRow> Rows,
    string Reason);

public static class EvidenceWeightAggregator
{
    private const string Ns = "VL.cog.evidence";

    public static EvidenceReport Aggregate(IEnumerable<Evidence> evidence, double threshold = 0.2)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (threshold < 0 || threshold > 1)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be in [0,1].");

        var arr = evidence.ToArray();
        var rows = arr
            .Select(e => new EvidenceRow(e.Source, e.Claim, e.Weight, e.Reliability, e.Weight * e.Reliability))
            .OrderBy(r => r.Source, StringComparer.Ordinal)
            .ToList();

        double totalEff = rows.Sum(r => r.EffectiveWeight);
        if (totalEff <= 0)
        {
            return new EvidenceReport(arr.Length, 0, 0, "inconclusive", threshold, rows,
                $"{Ns}: no effective weight; verdict=inconclusive.");
        }

        double weighted = rows.Sum(r => r.Claim * r.EffectiveWeight);
        double score = weighted / totalEff;
        string verdict = score > threshold ? "supports"
                       : score < -threshold ? "refutes"
                       : "inconclusive";

        string reason = $"{Ns}: {arr.Length} source(s), totalEff={totalEff:F3}; score={score:F3} (threshold={threshold:F2}); verdict={verdict}.";
        return new EvidenceReport(arr.Length, totalEff, score, verdict, threshold, rows, reason);
    }
}
