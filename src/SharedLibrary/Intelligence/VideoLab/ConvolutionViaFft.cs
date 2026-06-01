using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConvolutionResult(
    IReadOnlyList<double> Output,
    string Reason);

/// <summary>
/// Linear convolution of two real signals via FFT: c = a (*) b where
/// c[k] = sum_j a[j] * b[k-j]. Output length is |a| + |b| - 1. Pads to next
/// power of two, FFTs both, multiplies pointwise, inverse FFTs, takes the
/// real part. O((n+m) log(n+m)).
/// </summary>
public static class ConvolutionViaFft
{
    private const string Ns = "VL.cog.convfft";

    public static ConvolutionResult Convolve(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (a.Count == 0) throw new ArgumentException("a must be non-empty.", nameof(a));
        if (b.Count == 0) throw new ArgumentException("b must be non-empty.", nameof(b));

        int outLen = a.Count + b.Count - 1;
        int n = 1;
        while (n < outLen) n <<= 1;

        var ac = new Complex[n];
        var bc = new Complex[n];
        for (int i = 0; i < a.Count; i++) ac[i] = a[i];
        for (int i = 0; i < b.Count; i++) bc[i] = b[i];

        var A = FastFourierTransformIterative.Forward(ac).Spectrum;
        var B = FastFourierTransformIterative.Forward(bc).Spectrum;
        var C = new Complex[n];
        for (int i = 0; i < n; i++) C[i] = A[i] * B[i];
        var c = FastFourierTransformIterative.Inverse(C).Spectrum;

        var outArr = new double[outLen];
        for (int i = 0; i < outLen; i++) outArr[i] = c[i].Real;

        return new ConvolutionResult(outArr, $"{Ns} |a|={a.Count}, |b|={b.Count}, |c|={outLen}, fft={n}");
    }
}
