using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Shapley-value projector for cooperative coalitional games.
/// Given a characteristic function v : 2^N -&gt; R with v(emptyset) = 0,
/// computes phi_i = sum_{S subset N\{i}} |S|!(n-|S|-1)! / n! * (v(S U {i}) - v(S))
/// for each player. Coalitions are encoded as bitmasks (player i is bit i).
/// Sum of Shapley values equals v(N) (efficiency). Pure projection.
/// </summary>
public static class ShapleyValueProjector
{
    private const string Ns = "VL.cog.shapley";

    public static ShapleyReport Project(int playerCount, IReadOnlyDictionary<long, double> v)
    {
        if (playerCount <= 0 || playerCount > 20)
            throw new ArgumentOutOfRangeException(nameof(playerCount),
                "playerCount must be in [1,20].");
        ArgumentNullException.ThrowIfNull(v);

        var n = playerCount;
        var totalMasks = 1L << n;

        // Precompute factorials up to n.
        var fact = new long[n + 1];
        fact[0] = 1;
        for (var k = 1; k <= n; k++) fact[k] = fact[k - 1] * k;

        double Lookup(long mask)
        {
            if (mask == 0L) return 0.0;
            return v.TryGetValue(mask, out var val) ? val : 0.0;
        }

        var values = new double[n];
        for (var i = 0; i < n; i++)
        {
            var iBit = 1L << i;
            double phi = 0.0;
            for (var s = 0L; s < totalMasks; s++)
            {
                if ((s & iBit) != 0) continue; // S must exclude i
                var size = System.Numerics.BitOperations.PopCount((ulong)s);
                var weight = (double)(fact[size] * fact[n - size - 1]) / fact[n];
                var marginal = Lookup(s | iBit) - Lookup(s);
                phi += weight * marginal;
            }
            values[i] = phi;
        }

        double sum = 0.0;
        for (var i = 0; i < n; i++) sum += values[i];

        var reason = $"{Ns}: n={n} grand_value={Lookup(totalMasks - 1):F6} sum_phi={sum:F6}";
        return new ShapleyReport(n, values, sum, reason);
    }
}

public sealed record ShapleyReport(
    int PlayerCount,
    IReadOnlyList<double> Values,
    double Sum,
    string Reason);
