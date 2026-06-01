using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConvolutionReport(
    IReadOnlyList<double> Result,
    int LengthA,
    int LengthB,
    int OutputLength,
    string Reason);

/// <summary>
/// Linear convolution of two real sequences via the convolution theorem:
///   (a * b)[n] = sum_k a[k] b[n-k]   <=>   F(a*b) = F(a) . F(b)
/// Pads to the next power of two of length |a|+|b|-1 (zero-padding avoids circular wrap),
/// runs FFT, multiplies pointwise, runs inverse FFT, returns real parts.
/// Reduces an O(NM) direct convolution to O((N+M) log(N+M)).
/// </summary>
public static class ConvolutionTheoremProjector
{
    private const string Ns = "VL.cog.conv_thm";

    public static ConvolutionReport Convolve(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (a.Count == 0 || b.Count == 0) throw new ArgumentException("inputs must be non-empty.");

        int outLen = a.Count + b.Count - 1;
        int n = 1;
        while (n < outLen) n <<= 1;

        var ca = new Complex[n];
        var cb = new Complex[n];
        for (int i = 0; i < a.Count; i++) ca[i] = new Complex(a[i], 0);
        for (int i = 0; i < b.Count; i++) cb[i] = new Complex(b[i], 0);

        var fa = FftProjector.Forward(ca).Output;
        var fb = FftProjector.Forward(cb).Output;
        var prod = new Complex[n];
        for (int i = 0; i < n; i++) prod[i] = fa[i] * fb[i];
        var inv = FftProjector.Inverse(prod).Output;

        var result = new double[outLen];
        for (int i = 0; i < outLen; i++) result[i] = inv[i].Real;

        return new ConvolutionReport(
            result,
            a.Count,
            b.Count,
            outLen,
            $"{Ns}: F(a*b)=F(a)F(b); |a|={a.Count}, |b|={b.Count}, padded N={n}, output={outLen}.");
    }
}
