// ============================================================================
// ScoreAttribution — Innovation 5.9n
// ============================================================================
// 36TH FUSION. The CAUSAL DECOMPOSITION axis. Decomposes a final
// weighted-sum score into per-feature signed contributions and produces
// a percentage attribution table — answering "which feature pushed the
// score up, and which pulled it down?".
//
// score = Σ (feature_i * weight_i) + bias.
// signedContribution_i = feature_i * weight_i.
// sharePct_i = 100 * signedContribution_i / sum(|contributions|).
//
// Pure: no I/O, no clock, no DI. Deterministic order:
//   |signedContribution| desc; ties → name ordinal asc.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AttributionFeature(string Name, double Value, double Weight);

public sealed record AttributionRow(
    string Name,
    double Value,
    double Weight,
    double SignedContribution,
    double SharePct);

public sealed record ScoreAttributionReport(
    IReadOnlyList<AttributionRow> Rows,
    double Score,
    double Bias,
    double TotalAbsContribution,
    string Reason);

public static class ScoreAttribution
{
    private const string Ns = "VL.cog.attribution";

    public static ScoreAttributionReport Attribute(
        IReadOnlyList<AttributionFeature> features,
        double bias = 0.0)
    {
        ArgumentNullException.ThrowIfNull(features);

        if (features.Count == 0)
        {
            return new ScoreAttributionReport(
                Rows: Array.Empty<AttributionRow>(),
                Score: bias,
                Bias: bias,
                TotalAbsContribution: 0,
                Reason: $"{Ns}: empty features; score=bias={bias:0.000}.");
        }

        double sum = bias;
        double totalAbs = 0;
        var raw = new List<(string Name, double Value, double Weight, double Signed)>(features.Count);
        foreach (var f in features)
        {
            if (f is null) throw new ArgumentException("Feature is null.", nameof(features));
            var signed = f.Value * f.Weight;
            sum += signed;
            totalAbs += Math.Abs(signed);
            raw.Add((f.Name ?? string.Empty, f.Value, f.Weight, signed));
        }

        var rows = raw
            .OrderByDescending(r => Math.Abs(r.Signed))
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => new AttributionRow(
                r.Name, r.Value, r.Weight, r.Signed,
                SharePct: totalAbs > 0 ? 100.0 * Math.Abs(r.Signed) / totalAbs : 0))
            .ToArray();

        return new ScoreAttributionReport(
            Rows: rows,
            Score: sum,
            Bias: bias,
            TotalAbsContribution: totalAbs,
            Reason: $"{Ns}: score={sum:0.000} from {rows.Length} feature(s) + bias={bias:0.000}.");
    }
}
