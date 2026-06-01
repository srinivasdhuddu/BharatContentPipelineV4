// ============================================================================
// RecommendationProvenance — Innovation 5.9m
// ============================================================================
// 35TH FUSION. 1ST CAUSAL primitive. The lab now answers "WHY did you
// recommend that?" — given the named signals (and their numeric weights)
// that fed into a recommendation, surface the dominant signal, rank the
// contributors, and emit a human-readable rationale string.
//
// Pure: no I/O, no clock, no DI. Deterministic ordering: contribution
// (= |signal.Value * signal.Weight|) descending; ties broken by signal
// name ordinal ascending.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One named signal that fed a recommendation.</summary>
public sealed record ProvenanceSignal(string Name, double Value, double Weight);

/// <summary>One ranked contribution row — same shape as input plus contribution magnitude.</summary>
public sealed record ProvenanceContribution(
    string Name,
    double Value,
    double Weight,
    double Contribution,
    double SharePct);

public sealed record ProvenanceReport(
    IReadOnlyList<ProvenanceContribution> RankedContributions,
    string DominantSignal,
    double TotalAbsContribution,
    string Rationale,
    string Reason);

public static class RecommendationProvenance
{
    private const string Ns = "VL.cog.provenance";

    public static ProvenanceReport Explain(IReadOnlyList<ProvenanceSignal> signals)
    {
        ArgumentNullException.ThrowIfNull(signals);
        if (signals.Count == 0)
        {
            return new ProvenanceReport(
                Array.Empty<ProvenanceContribution>(),
                DominantSignal: string.Empty,
                TotalAbsContribution: 0,
                Rationale: "No signals provided.",
                Reason: $"{Ns}: empty input.");
        }

        double totalAbs = 0;
        var raw = new List<(string Name, double Value, double Weight, double Contribution)>(signals.Count);
        foreach (var s in signals)
        {
            if (s is null) throw new ArgumentException("Signal is null.", nameof(signals));
            var c = Math.Abs(s.Value * s.Weight);
            totalAbs += c;
            raw.Add((s.Name ?? string.Empty, s.Value, s.Weight, c));
        }

        var ranked = raw
            .OrderByDescending(r => r.Contribution)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => new ProvenanceContribution(
                r.Name, r.Value, r.Weight, r.Contribution,
                SharePct: totalAbs > 0 ? 100.0 * r.Contribution / totalAbs : 0))
            .ToArray();

        var dominant = ranked[0].Name;
        var top = ranked[0];
        var rationale = totalAbs > 0
            ? $"Top driver: '{top.Name}' ({top.SharePct:0.0}% of weighted evidence)."
            : "All signals neutral.";

        return new ProvenanceReport(
            RankedContributions: ranked,
            DominantSignal: dominant,
            TotalAbsContribution: totalAbs,
            Rationale: rationale,
            Reason: $"{Ns}: {ranked.Length} signal(s); total={totalAbs:0.000}.");
    }
}
