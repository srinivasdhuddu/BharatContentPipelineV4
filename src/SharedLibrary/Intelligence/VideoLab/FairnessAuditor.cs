// ============================================================================
// FairnessAuditor — Innovation 5.9bl
// ============================================================================
// 86TH FUSION. The FAIRNESS axis. Given a distribution of (entity,
// outcome) values (non-negative), project fairness summary statistics:
//
//   Gini = (Σ_i Σ_j |x_i - x_j|) / (2 n^2 mean)   when mean > 0, else 0
//   Range = max - min
//   MaxMinRatio = max / min  (NaN when min = 0)
//
// Plus the bottom and top entity by outcome.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FairnessOutcome(string Entity, double Value)
{
    public string Entity { get; } = string.IsNullOrWhiteSpace(Entity)
        ? throw new ArgumentException("Entity required.", nameof(Entity))
        : Entity;
    public double Value { get; } = Value < 0
        ? throw new ArgumentOutOfRangeException(nameof(Value), "Value must be >= 0.")
        : Value;
}

public sealed record FairnessReport(
    int EntityCount,
    double Mean,
    double Min,
    double Max,
    double Range,
    double MaxMinRatio,
    double Gini,
    string? BottomEntity,
    string? TopEntity,
    string Reason);

public static class FairnessAuditor
{
    private const string Ns = "VL.cog.fairness";

    public static FairnessReport Audit(IEnumerable<FairnessOutcome> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        var arr = outcomes.ToArray();
        int n = arr.Length;

        if (n == 0)
        {
            return new FairnessReport(0, 0, 0, 0, 0, double.NaN, 0, null, null,
                $"{Ns}: empty outcome set.");
        }

        var values = arr.Select(o => o.Value).ToArray();
        double mean = values.Average();
        double min = values.Min();
        double max = values.Max();
        double range = max - min;
        double ratio = min == 0 ? double.NaN : max / min;

        double gini = 0;
        if (mean > 0)
        {
            double absSum = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    absSum += Math.Abs(values[i] - values[j]);
            gini = absSum / (2.0 * n * n * mean);
        }

        string bottom = arr.OrderBy(o => o.Value).ThenBy(o => o.Entity, StringComparer.Ordinal).First().Entity;
        string top = arr.OrderByDescending(o => o.Value).ThenBy(o => o.Entity, StringComparer.Ordinal).First().Entity;

        string reason = $"{Ns}: n={n}, mean={mean:F3}, range=[{min:F3}..{max:F3}]; Gini={gini:F4}, maxMinRatio={(double.IsNaN(ratio) ? "NaN" : ratio.ToString("F3"))}.";
        return new FairnessReport(n, mean, min, max, range, ratio, gini, bottom, top, reason);
    }
}
