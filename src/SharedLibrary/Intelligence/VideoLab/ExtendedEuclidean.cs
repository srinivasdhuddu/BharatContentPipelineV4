using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ExtendedGcdResult(long Gcd, long X, long Y, string Reason);

public sealed record ModularInverseResult(bool Exists, long Inverse, long Modulus, string Reason);

/// <summary>
/// Extended Euclidean algorithm: given a, b returns (g, x, y) with a*x + b*y = g = gcd(a, b).
/// Iterative formulation; signs follow standard recurrences. From the identity we derive the
/// modular inverse: a^{-1} mod m exists iff gcd(a, m) == 1, and equals x mod m.
/// </summary>
public static class ExtendedEuclidean
{
    private const string Ns = "VL.cog.exteuclid";

    public static ExtendedGcdResult Compute(long a, long b)
    {
        long oldR = a, r = b;
        long oldS = 1, s = 0;
        long oldT = 0, t = 1;
        while (r != 0)
        {
            long q = oldR / r;
            (oldR, r) = (r, oldR - q * r);
            (oldS, s) = (s, oldS - q * s);
            (oldT, t) = (t, oldT - q * t);
        }
        // Normalise gcd to non-negative.
        if (oldR < 0) { oldR = -oldR; oldS = -oldS; oldT = -oldT; }
        return new ExtendedGcdResult(oldR, oldS, oldT,
            $"{Ns} a*x+b*y=g; g={oldR}");
    }

    /// <summary>
    /// Modular multiplicative inverse of a mod m. Returns Exists=false when gcd(a,m) != 1.
    /// </summary>
    public static ModularInverseResult ModularInverse(long a, long m)
    {
        if (m <= 0) throw new ArgumentOutOfRangeException(nameof(m), "modulus must be positive.");
        var g = Compute(a, m);
        if (g.Gcd != 1)
            return new ModularInverseResult(false, 0, m,
                $"{Ns} no inverse; gcd({a},{m})={g.Gcd}");
        long inv = ((g.X % m) + m) % m;
        return new ModularInverseResult(true, inv, m,
            $"{Ns} a^-1 mod m = {inv}");
    }
}
