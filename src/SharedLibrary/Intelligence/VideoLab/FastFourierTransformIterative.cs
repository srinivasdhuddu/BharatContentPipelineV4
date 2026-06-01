using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FftResult(
    IReadOnlyList<Complex> Spectrum,
    string Reason);

/// <summary>
/// Iterative radix-2 Cooley-Tukey FFT with bit-reversal permutation.
/// Length must be a power of two. Computes X_k = sum_{n=0..N-1} x_n
/// exp(-2 pi i k n / N). Inverse pass uses +2 pi i and divides by N.
/// O(N log N) time, O(N) extra space (in-place on a copy).
/// </summary>
public static class FastFourierTransformIterative
{
    private const string Ns = "VL.cog.fft";

    public static FftResult Forward(IReadOnlyList<Complex> x) => Run(x, inverse: false);
    public static FftResult Inverse(IReadOnlyList<Complex> X) => Run(X, inverse: true);

    private static FftResult Run(IReadOnlyList<Complex> input, bool inverse)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        int n = input.Count;
        if (n == 0) throw new ArgumentException("input must be non-empty.", nameof(input));
        if ((n & (n - 1)) != 0) throw new ArgumentException("length must be a power of two.", nameof(input));

        var a = new Complex[n];
        for (int i = 0; i < n; i++) a[i] = input[i];

        // Bit-reversal permutation.
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }

        // Butterflies.
        double sign = inverse ? 1.0 : -1.0;
        for (int len = 2; len <= n; len <<= 1)
        {
            double angle = sign * 2.0 * Math.PI / len;
            var wlen = new Complex(Math.Cos(angle), Math.Sin(angle));
            for (int i = 0; i < n; i += len)
            {
                var w = Complex.One;
                int half = len >> 1;
                for (int k = 0; k < half; k++)
                {
                    var u = a[i + k];
                    var v = a[i + k + half] * w;
                    a[i + k] = u + v;
                    a[i + k + half] = u - v;
                    w *= wlen;
                }
            }
        }

        if (inverse) for (int i = 0; i < n; i++) a[i] /= n;

        return new FftResult(a, $"{Ns} n={n}, dir={(inverse ? "inv" : "fwd")}");
    }
}
