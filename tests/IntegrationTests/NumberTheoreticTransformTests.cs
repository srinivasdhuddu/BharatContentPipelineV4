using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class NumberTheoreticTransformTests
{
    [Fact]
    public void Forward_Inverse_RoundTrip()
    {
        var x = new long[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var X = NumberTheoreticTransform.Forward(x);
        var y = NumberTheoreticTransform.Inverse(X.Spectrum);
        for (int i = 0; i < 8; i++) Assert.Equal(x[i], y.Spectrum[i]);
    }

    [Fact]
    public void Forward_ConvolutionMatchesNaive()
    {
        // Compute convolution of [1,2,3,4] and [5,6,7,8] via NTT, padded to length 8.
        long[] a = new long[8] { 1, 2, 3, 4, 0, 0, 0, 0 };
        long[] b = new long[8] { 5, 6, 7, 8, 0, 0, 0, 0 };
        var A = NumberTheoreticTransform.Forward(a).Spectrum;
        var B = NumberTheoreticTransform.Forward(b).Spectrum;
        var C = new long[8];
        for (int i = 0; i < 8; i++) C[i] = A[i] * B[i] % NumberTheoreticTransform.P;
        var c = NumberTheoreticTransform.Inverse(C).Spectrum;
        // Naive: c[k] = sum a[j] * b[k-j].
        long[] expect = new long[7];
        for (int k = 0; k < 7; k++)
            for (int j = 0; j <= k; j++)
                if (j < 4 && k - j < 4) expect[k] += (long)(j == 0 ? 1 : j == 1 ? 2 : j == 2 ? 3 : 4)
                                                     * (k - j == 0 ? 5 : k - j == 1 ? 6 : k - j == 2 ? 7 : 8);
        for (int k = 0; k < 7; k++) Assert.Equal(expect[k], c[k]);
    }

    [Fact]
    public void ModPow_Inverse_Identity()
    {
        long a = 7;
        long inv = NumberTheoreticTransform.ModInverse(a, NumberTheoreticTransform.P);
        Assert.Equal(1L, a * inv % NumberTheoreticTransform.P);
    }

    [Fact]
    public void Forward_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => NumberTheoreticTransform.Forward(null!));
        Assert.Throws<ArgumentException>(() => NumberTheoreticTransform.Forward(Array.Empty<long>()));
        Assert.Throws<ArgumentException>(() => NumberTheoreticTransform.Forward(new long[3]));
    }
}
