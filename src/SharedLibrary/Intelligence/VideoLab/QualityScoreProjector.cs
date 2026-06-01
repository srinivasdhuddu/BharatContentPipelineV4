// ============================================================================
// QualityScoreProjector — Innovation 5.9bd
// ============================================================================
// 78TH FUSION. The QUALITY axis. Given a set of weighted dimensions each
// with a score ∈[0,1] and a non-negative weight, project a composite
// quality score = Σ(weight_i * score_i) / Σ(weight_i), and assign a
// band label:
//   ≥ 0.85 → "gold"
//   ≥ 0.70 → "silver"
//   ≥ 0.50 → "bronze"
//   else  → "fail"
//
// Reports per-dimension contribution = weight_i * score_i / Σ(weight),
// ordered by contribution desc then name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QualityDimension(string Name, double Score, double Weight)
{
    public string Name { get; } = Validate(Name, Score, Weight);

    private static string Validate(string name, double score, double weight)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (score < 0 || score > 1)
            throw new ArgumentOutOfRangeException(nameof(score), "Score must be in [0,1].");
        if (!(weight >= 0))
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be >= 0.");
        return name;
    }
}

public sealed record QualityRow(string Name, double Score, double Weight, double Contribution);

public sealed record QualityReport(
    int DimensionCount,
    double TotalWeight,
    double CompositeScore,
    string Band,
    IReadOnlyList<QualityRow> Rows,
    string Reason);

public static class QualityScoreProjector
{
    private const string Ns = "VL.cog.quality";

    public static QualityReport Project(IEnumerable<QualityDimension> dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        var arr = dimensions.ToArray();

        double totalW = arr.Sum(d => d.Weight);
        double composite = 0;
        var rows = new List<QualityRow>(arr.Length);
        foreach (var d in arr)
        {
            double contrib = totalW > 0 ? d.Weight * d.Score / totalW : 0;
            composite += contrib;
            rows.Add(new QualityRow(d.Name, d.Score, d.Weight, contrib));
        }

        var ordered = rows
            .OrderByDescending(r => r.Contribution)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();

        string band = composite >= 0.85 ? "gold"
                    : composite >= 0.70 ? "silver"
                    : composite >= 0.50 ? "bronze"
                    : "fail";

        string reason = arr.Length == 0
            ? $"{Ns}: empty dimension set; composite=0, band=fail."
            : $"{Ns}: {arr.Length} dimension(s), totalWeight={totalW:F3}; composite={composite:F4}, band={band}.";

        return new QualityReport(arr.Length, totalW, composite, band, ordered, reason);
    }
}
