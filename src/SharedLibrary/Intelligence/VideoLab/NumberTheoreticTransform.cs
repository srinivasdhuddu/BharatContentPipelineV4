using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NttResult(
    IReadOnlyList<long> Spectrum,
    long Modulus,
    long PrimitiveRoot,
    string Reason);

/// <summary>
/// Number-Theoretic Transform over the prime field F_p with p = 998244353
/// (a NTT-friendly prime: p = 119 * 2^23 + 1, primitive root 3). Computes
/// the modular DFT iteratively in O(N log N) using a length-N principal
/// 2^k-th root of unity g^((p-1)/N) mod p. Useful for exact integer
/// convolution / large-integer multiplication. Length must be a power of
/// two dividing p - 1 (so up to 2^23 = 8388608).
/// </summary>
public static class NumberTheoreticTransform
{
    private const string Ns = "VL.cog.ntt";
    public const long P = 998244353L;
    public const long G = 3L; // primitive root mod P

    public static NttResult Forward(IReadOnlyList<long> x) => Run(x, inverse: false);
    public static NttResult Inverse(IReadOnlyList<long> X) => Run(X, inverse: true);

    private static NttResult Run(IReadOnlyList<long> input, bool inverse)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        int n = input.Count;
        if (n == 0) throw new ArgumentException("input must be non-empty.", nameof(input));
        if ((n & (n - 1)) != 0) throw new ArgumentException("length must be a power of two.", nameof(input));
        if (n > (1 << 23)) throw new ArgumentException("length too large for P=998244353.", nameof(input));

        var a = new long[n];
        for (int i = 0; i < n; i++)
        {
            long v = input[i] % P; if (v < 0) v += P;
            a[i] = v;
        }

        // Bit-reverse permutation.
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            // primitive root of unity of order len: g^((P-1)/len) [or its inverse].
            long w_len = ModPow(G, (P - 1) / len, P);
            if (inverse) w_len = ModInverse(w_len, P);
            for (int i = 0; i < n; i += len)
            {
                long w = 1;
                int half = len >> 1;
                for (int k = 0; k < half; k++)
                {
                    long u = a[i + k];
                    long v = a[i + k + half] * w % P;
                    a[i + k] = (u + v) % P;
                    a[i + k + half] = (u - v + P) % P;
                    w = w * w_len % P;
                }
            }
        }

        if (inverse)
        {
            long ninv = ModInverse(n, P);
            for (int i = 0; i < n; i++) a[i] = a[i] * ninv % P;
        }

        return new NttResult(a, P, G, $"{Ns} n={n}, p={P}, dir={(inverse ? "inv" : "fwd")}");
    }

    public static long ModPow(long b, long e, long m)
    {
        long r = 1 % m;
        b %= m; if (b < 0) b += m;
        while (e > 0)
        {
            if ((e & 1) == 1) r = r * b % m;
            b = b * b % m;
            e >>= 1;
        }
        return r;
    }

    public static long ModInverse(long a, long m) => ModPow(a, m - 2, m);
}
