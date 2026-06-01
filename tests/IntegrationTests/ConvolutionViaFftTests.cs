using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ConvolutionViaFftTests
{
    [Fact]
    public void Convolve_Polynomials_MatchesNaive()
    {
        // (1 + 2x + 3x^2) * (4 + 5x) = 4 + 13x + 22x^2 + 15x^3.
        var a = new double[] { 1, 2, 3 };
        var b = new double[] { 4, 5 };
        var r = ConvolutionViaFft.Convolve(a, b).Output;
        Assert.Equal(4.0, r[0], 9);
        Assert.Equal(13.0, r[1], 9);
        Assert.Equal(22.0, r[2], 9);
        Assert.Equal(15.0, r[3], 9);
    }

    [Fact]
    public void Convolve_DeltaIdentity()
    {
        // x * [1,0,0,...] = x (zero-padded to len(a)+len(delta)-1).
        var a = new double[] { 5, 4, 3, 2, 1 };
        var delta = new double[] { 1, 0, 0 };
        var r = ConvolutionViaFft.Convolve(a, delta).Output;
        for (int i = 0; i < 5; i++) Assert.Equal(a[i], r[i], 9);
    }

    [Fact]
    public void Convolve_OutputLengthCorrect()
    {
        var a = new double[10];
        var b = new double[7];
        var r = ConvolutionViaFft.Convolve(a, b).Output;
        Assert.Equal(16, r.Count);
    }

    [Fact]
    public void Convolve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ConvolutionViaFft.Convolve(null!, new double[] { 1 }));
        Assert.Throws<ArgumentNullException>(() => ConvolutionViaFft.Convolve(new double[] { 1 }, null!));
        Assert.Throws<ArgumentException>(() => ConvolutionViaFft.Convolve(Array.Empty<double>(), new double[] { 1 }));
        Assert.Throws<ArgumentException>(() => ConvolutionViaFft.Convolve(new double[] { 1 }, Array.Empty<double>()));
    }
}
