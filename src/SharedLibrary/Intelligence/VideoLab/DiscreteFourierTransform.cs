using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DftReport(
    IReadOnlyList<Complex> Spectrum,
    int Length,
    bool Inverse,
    string Reason);

/// <summary>
/// Naive discrete Fourier transform, O(N^2), for any length N (not restricted to powers of two).
/// Forward: X_k = sum_{n=0}^{N-1} x_n exp(-2*pi*i*k*n/N).
/// Inverse: x_n = (1/N) sum_{k=0}^{N-1} X_k exp(+2*pi*i*k*n/N).
/// Used as a ground-truth reference and to handle non-power-of-two lengths
/// where FftProjector is not applicable.
/// </summary>
public static class DiscreteFourierTransform
{
    private const string Ns = "VL.cog.dft";

    public static DftReport Forward(IReadOnlyList<Complex> input) => Run(input, inverse: false);
    public static DftReport Inverse(IReadOnlyList<Complex> input) => Run(input, inverse: true);

    private static DftReport Run(IReadOnlyList<Complex> input, bool inverse)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        int n = input.Count;
        if (n == 0) throw new ArgumentException("input must be non-empty.", nameof(input));

        var output = new Complex[n];
        double sign = inverse ? +1.0 : -1.0;
        for (int k = 0; k < n; k++)
        {
            Complex acc = Complex.Zero;
            for (int j = 0; j < n; j++)
            {
                double angle = sign * 2.0 * Math.PI * k * j / n;
                acc += input[j] * new Complex(Math.Cos(angle), Math.Sin(angle));
            }
            output[k] = inverse ? acc / n : acc;
        }

        return new DftReport(
            output,
            n,
            inverse,
            $"{Ns}: O(N^2) {(inverse ? "inverse" : "forward")} DFT, N={n}.");
    }
}
