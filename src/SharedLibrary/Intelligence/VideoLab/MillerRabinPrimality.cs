using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PrimalityReport(bool IsProbablyPrime, int Witnesses, string Reason);

/// <summary>
/// Miller-Rabin probabilistic primality test on 64-bit unsigned integers.
/// Writes n-1 = 2^s * d (d odd); for each base a, n is composite iff
/// a^d != 1 (mod n) AND a^(2^r * d) != n-1 (mod n) for all r in [0, s).
/// We use the standard deterministic witness set
/// {2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37}
/// which is sufficient for all n &lt; 2^64 (Sinclair / Forisek-Jancina).
/// </summary>
public static class MillerRabinPrimality
{
    private const string Ns = "VL.cog.miller";

    private static readonly ulong[] DeterministicWitnesses =
        { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37 };

    public static PrimalityReport IsPrime(ulong n)
    {
        if (n < 2) return new PrimalityReport(false, 0, $"{Ns} n<2 composite");
        if (n < 4) return new PrimalityReport(true, 0, $"{Ns} small prime");
        if ((n & 1UL) == 0) return new PrimalityReport(false, 0, $"{Ns} even>2");

        ulong d = n - 1;
        int s = 0;
        while ((d & 1UL) == 0) { d >>= 1; s++; }

        int used = 0;
        foreach (var a in DeterministicWitnesses)
        {
            if (a % n == 0) continue;
            used++;
            if (!Witness(a, d, s, n))
                return new PrimalityReport(false, used,
                    $"{Ns} composite witness a={a}");
        }
        return new PrimalityReport(true, used,
            $"{Ns} prime; witnesses={used}");
    }

    private static bool Witness(ulong a, ulong d, int s, ulong n)
    {
        ulong x = ModPow(a, d, n);
        if (x == 1 || x == n - 1) return true;
        for (int r = 1; r < s; r++)
        {
            x = MulMod(x, x, n);
            if (x == n - 1) return true;
        }
        return false;
    }

    private static ulong MulMod(ulong a, ulong b, ulong m)
    {
        // Use BigInteger to avoid 64-bit overflow when a*b > 2^64.
        return (ulong)((BigInteger)a * b % m);
    }

    private static ulong ModPow(ulong b, ulong e, ulong m)
    {
        if (m == 1) return 0;
        ulong r = 1; b %= m;
        while (e > 0)
        {
            if ((e & 1UL) == 1) r = MulMod(r, b, m);
            e >>= 1;
            if (e > 0) b = MulMod(b, b, m);
        }
        return r;
    }
}
