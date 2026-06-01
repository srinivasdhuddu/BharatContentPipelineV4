using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LpRoundingReport(
    IReadOnlyList<int> Rounded,
    int OneCount,
    double Threshold,
    string Reason);

/// <summary>
/// Deterministic threshold rounding of an LP-relaxed fractional solution x* in [0,1]^n
/// to an integral 0/1 vector. For weighted vertex cover with threshold tau = 1/2 the
/// rounded solution is feasible (every constraint x_u + x_v &gt;= 1 has at least one
/// endpoint &gt;= 1/2) and cost &lt;= 2 * LP &lt;= 2 * OPT. We expose tau as a parameter
/// (default 0.5).
/// </summary>
public static class LpRoundingProjector
{
    private const string Ns = "VL.cog.lpround";

    public static LpRoundingReport Round(IReadOnlyList<double> fractional, double threshold = 0.5)
    {
        if (fractional is null) throw new ArgumentNullException(nameof(fractional));
        if (fractional.Count == 0) throw new ArgumentException("empty input.", nameof(fractional));
        if (threshold < 0 || threshold > 1) throw new ArgumentOutOfRangeException(nameof(threshold));
        for (int i = 0; i < fractional.Count; i++)
        {
            double x = fractional[i];
            if (x < 0 || x > 1) throw new ArgumentOutOfRangeException(nameof(fractional), $"x[{i}]={x} not in [0,1]");
        }

        var rounded = new int[fractional.Count];
        int ones = 0;
        for (int i = 0; i < fractional.Count; i++)
        {
            if (fractional[i] >= threshold) { rounded[i] = 1; ones++; }
            else rounded[i] = 0;
        }

        return new LpRoundingReport(
            rounded,
            ones,
            threshold,
            $"{Ns}: deterministic threshold rounding tau={threshold}; |1-set|={ones}/{fractional.Count}.");
    }
}
