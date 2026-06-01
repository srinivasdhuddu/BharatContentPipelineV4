using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CrtResult(bool Exists, BigInteger Solution, BigInteger Modulus, string Reason);

/// <summary>
/// Chinese Remainder Theorem — generalised (non-coprime moduli supported).
/// Given congruences x ≡ r_i (mod m_i), iteratively merges two at a time:
/// solution exists iff (r_1 - r_2) is divisible by g = gcd(m_1, m_2);
/// the merged modulus is lcm(m_1, m_2). All work is done in BigInteger to
/// support arbitrarily large moduli.
/// </summary>
public static class ChineseRemainderTheorem
{
    private const string Ns = "VL.cog.crt";

    public static CrtResult Solve(IReadOnlyList<BigInteger> remainders, IReadOnlyList<BigInteger> moduli)
    {
        if (remainders is null) throw new ArgumentNullException(nameof(remainders));
        if (moduli is null) throw new ArgumentNullException(nameof(moduli));
        if (remainders.Count != moduli.Count)
            throw new ArgumentException("remainders and moduli must have equal length.");
        if (remainders.Count == 0)
            throw new ArgumentException("at least one congruence required.");
        for (int i = 0; i < moduli.Count; i++)
            if (moduli[i] <= 0) throw new ArgumentOutOfRangeException(nameof(moduli), "moduli must be positive.");

        BigInteger r = ((remainders[0] % moduli[0]) + moduli[0]) % moduli[0];
        BigInteger m = moduli[0];

        for (int i = 1; i < remainders.Count; i++)
        {
            BigInteger r2 = ((remainders[i] % moduli[i]) + moduli[i]) % moduli[i];
            BigInteger m2 = moduli[i];
            BigInteger g = BigInteger.GreatestCommonDivisor(m, m2);
            BigInteger diff = r2 - r;
            if (diff % g != 0)
                return new CrtResult(false, 0, 0,
                    $"{Ns} inconsistent at i={i}; gcd={g} does not divide r2-r");

            BigInteger lcm = m / g * m2;
            // Solve m * k ≡ (r2 - r) (mod m2); equivalently (m/g)*k ≡ (diff/g) (mod m2/g).
            BigInteger m1g = m / g;
            BigInteger m2g = m2 / g;
            BigInteger d = diff / g;
            BigInteger inv = ModInverse(((m1g % m2g) + m2g) % m2g, m2g);
            BigInteger k = (d % m2g * inv) % m2g;
            r = ((r + m * k) % lcm + lcm) % lcm;
            m = lcm;
        }
        return new CrtResult(true, r, m, $"{Ns} x ≡ {r} (mod {m})");
    }

    private static BigInteger ModInverse(BigInteger a, BigInteger m)
    {
        // Extended Euclid in BigInteger.
        BigInteger oldR = a, rr = m;
        BigInteger oldS = 1, ss = 0;
        while (rr != 0)
        {
            BigInteger q = oldR / rr;
            (oldR, rr) = (rr, oldR - q * rr);
            (oldS, ss) = (ss, oldS - q * ss);
        }
        if (oldR != 1 && oldR != -1)
            throw new InvalidOperationException("non-invertible (should be unreachable here).");
        BigInteger inv = oldR == 1 ? oldS : -oldS;
        return ((inv % m) + m) % m;
    }
}
