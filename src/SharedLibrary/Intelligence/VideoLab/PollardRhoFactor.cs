using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FactorResult(bool Found, ulong Factor, int Iterations, string Reason);

/// <summary>
/// Pollard's Rho integer factorisation with Brent's cycle-detection variant.
/// Iterates x_{k+1} = (x_k^2 + c) mod n; the cycle in (x mod p) for any prime
/// factor p has expected length O(sqrt(p)) by the birthday bound.
/// gcd(|x - y|, n) is computed in batches of 128 to amortise the gcd cost.
/// On gcd == n the run is restarted with a fresh seed/c. Returns a non-trivial
/// factor (1 &lt; f &lt; n) when found; trivial cases (n &lt; 4, even) handled
/// directly. Caller should verify residual via Miller-Rabin.
/// </summary>
public static class PollardRhoFactor
{
    private const string Ns = "VL.cog.rho";
    private const int MaxRestarts = 16;

    public static FactorResult Factor(ulong n)
    {
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(n), "n must be >= 2.");
        if ((n & 1UL) == 0)
            return new FactorResult(true, 2, 0, $"{Ns} even; factor=2");
        if (MillerRabinPrimality.IsPrime(n).IsProbablyPrime)
            return new FactorResult(false, n, 0, $"{Ns} prime; no non-trivial factor");

        var rng = new Random(1);
        int totalIter = 0;
        for (int attempt = 0; attempt < MaxRestarts; attempt++)
        {
            ulong y = (ulong)rng.NextInt64(2, long.MaxValue) % (n - 2) + 2;
            ulong c = (ulong)rng.NextInt64(1, long.MaxValue) % (n - 1) + 1;
            ulong m = 128;
            ulong g = 1, r = 1, q = 1, x = 0, ys = 0;

            while (g == 1)
            {
                x = y;
                for (ulong i = 0; i < r; i++) y = (MulMod(y, y, n) + c) % n;
                ulong k = 0;
                while (k < r && g == 1)
                {
                    ys = y;
                    ulong limit = Math.Min(m, r - k);
                    for (ulong i = 0; i < limit; i++)
                    {
                        y = (MulMod(y, y, n) + c) % n;
                        ulong diff = x > y ? x - y : y - x;
                        q = MulMod(q, diff, n);
                        totalIter++;
                    }
                    g = Gcd(q, n);
                    k += m;
                }
                r <<= 1;
            }

            if (g == n)
            {
                // Backtrack one step at a time from ys.
                do
                {
                    ys = (MulMod(ys, ys, n) + c) % n;
                    ulong diff = x > ys ? x - ys : ys - x;
                    g = Gcd(diff, n);
                    totalIter++;
                } while (g == 1);
            }

            if (g != n && g != 0)
                return new FactorResult(true, g, totalIter,
                    $"{Ns} factor={g}; iters={totalIter}");
        }
        return new FactorResult(false, 0, totalIter,
            $"{Ns} no factor after {MaxRestarts} restarts");
    }

    private static ulong Gcd(ulong a, ulong b)
    {
        while (b != 0) { var t = a % b; a = b; b = t; }
        return a;
    }

    private static ulong MulMod(ulong a, ulong b, ulong m)
    {
        return (ulong)((BigInteger)a * b % m);
    }
}
