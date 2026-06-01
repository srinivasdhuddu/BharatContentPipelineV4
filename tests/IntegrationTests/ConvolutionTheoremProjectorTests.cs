using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConvolutionTheoremProjectorTests
{
    [Fact]
    public void Convolve_MatchesDirectConvolution_Small()
    {
        var a = new[] { 1.0, 2.0, 3.0 };
        var b = new[] { 4.0, 5.0, 6.0 };
        // Direct: [4, 13, 28, 27, 18]
        var r = ConvolutionTheoremProjector.Convolve(a, b);
        Assert.Equal(5, r.OutputLength);
        Assert.Equal(4.0, r.Result[0], 6);
        Assert.Equal(13.0, r.Result[1], 6);
        Assert.Equal(28.0, r.Result[2], 6);
        Assert.Equal(27.0, r.Result[3], 6);
        Assert.Equal(18.0, r.Result[4], 6);
    }

    [Fact]
    public void Convolve_DeltaIdentity()
    {
        var a = new[] { 7.0, 8.0, 9.0 };
        var delta = new[] { 1.0 };
        var r = ConvolutionTheoremProjector.Convolve(a, delta);
        Assert.Equal(3, r.OutputLength);
        for (int i = 0; i < 3; i++) Assert.Equal(a[i], r.Result[i], 6);
    }

    [Fact]
    public void Convolve_Validates_NonEmpty()
    {
        Assert.Throws<ArgumentException>(() => ConvolutionTheoremProjector.Convolve(Array.Empty<double>(), new[] { 1.0 }));
        Assert.Throws<ArgumentException>(() => ConvolutionTheoremProjector.Convolve(new[] { 1.0 }, Array.Empty<double>()));
    }

    [Fact]
    public void Convolve_Validates_Null()
    {
        Assert.Throws<ArgumentNullException>(() => ConvolutionTheoremProjector.Convolve(null!, new[] { 1.0 }));
        Assert.Throws<ArgumentNullException>(() => ConvolutionTheoremProjector.Convolve(new[] { 1.0 }, null!));
    }

    [Fact]
    public void Convolve_OutputLength_IsNplusMminus1()
    {
        var r = ConvolutionTheoremProjector.Convolve(new double[10], new double[7]);
        Assert.Equal(16, r.OutputLength);
    }

    [Fact]
    public void Convolve_LinearityHolds()
    {
        var a = new[] { 1.0, 2.0, 3.0, 4.0 };
        var b = new[] { 0.5, 1.5 };
        var r = ConvolutionTheoremProjector.Convolve(a, b);
        // Sum check: sum(a*b) = sum(a) * sum(b)
        double sumA = 10, sumB = 2.0, expected = sumA * sumB;
        double total = 0;
        foreach (var v in r.Result) total += v;
        Assert.Equal(expected, total, 6);
    }
}
