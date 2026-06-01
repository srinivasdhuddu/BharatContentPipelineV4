using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Radix-2 Cooley-Tukey FFT projector for power-of-two-length sequences.
/// Iterative bit-reversal layout followed by log2(N) butterfly stages.
/// Forward DFT: X_k = sum_{n=0}^{N-1} x_n * exp(-2*pi*i*k*n/N).
/// Inverse: divide by N. Pure projection - no I/O.
/// </summary>
public static class FftProjector
{
    private const string Ns = "VL.cog.fft";

    public static FftReport Forward(IReadOnlyList<Complex> input)
        => Run(input, inverse: false);

    public static FftReport Inverse(IReadOnlyList<Complex> input)
        => Run(input, inverse: true);

    private static FftReport Run(IReadOnlyList<Complex> input, bool inverse)
    {
        ArgumentNullException.ThrowIfNull(input);
        var n = input.Count;
        if (n == 0)
            throw new ArgumentException("Input must be non-empty.", nameof(input));
        if ((n & (n - 1)) != 0)
            throw new ArgumentException("Input length must be a power of two.", nameof(input));

        // Bit-reversal permutation.
        var data = new Complex[n];
        for (var i = 0; i < n; i++) data[i] = input[i];
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (data[i], data[j]) = (data[j], data[i]);
        }

        var sign = inverse ? 2.0 : -2.0;
        for (var len = 2; len <= n; len <<= 1)
        {
            var half = len >> 1;
            var theta = sign * Math.PI / len;
            var wStep = new Complex(Math.Cos(theta), Math.Sin(theta));
            for (var i = 0; i < n; i += len)
            {
                var w = Complex.One;
                for (var k = 0; k < half; k++)
                {
                    var t = w * data[i + k + half];
                    var u = data[i + k];
                    data[i + k] = u + t;
                    data[i + k + half] = u - t;
                    w *= wStep;
                }
            }
        }

        if (inverse)
        {
            for (var i = 0; i < n; i++) data[i] /= n;
        }

        var stages = (int)Math.Log2(n);
        var reason = $"{Ns}: n={n} stages={stages} inverse={inverse}";
        return new FftReport(data, n, stages, inverse, reason);
    }
}

public sealed record FftReport(
    IReadOnlyList<Complex> Output,
    int Length,
    int Stages,
    bool IsInverse,
    string Reason);
