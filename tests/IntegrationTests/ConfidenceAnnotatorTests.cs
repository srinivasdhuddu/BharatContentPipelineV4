using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConfidenceAnnotatorTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => ConfidenceAnnotator.Annotate(null!));

    [Fact]
    public void Empty_yields_invalid_zero_ci()
    {
        var r = ConfidenceAnnotator.Annotate(Array.Empty<double>());
        Assert.False(r.IsCiValid);
        Assert.Equal(0, r.Mean);
        Assert.Equal(0, r.SampleCount);
    }

    [Fact]
    public void Singleton_yields_invalid_degenerate_ci()
    {
        var r = ConfidenceAnnotator.Annotate(new[] { 5.0 });
        Assert.False(r.IsCiValid);
        Assert.Equal(5.0, r.Mean);
        Assert.Equal(5.0, r.Lower95);
        Assert.Equal(5.0, r.Upper95);
    }

    [Fact]
    public void Two_equal_samples_yield_zero_stddev_zero_width_ci()
    {
        var r = ConfidenceAnnotator.Annotate(new[] { 5.0, 5.0 });
        Assert.True(r.IsCiValid);
        Assert.Equal(5.0, r.Mean);
        Assert.Equal(0.0, r.StdDev);
        Assert.Equal(5.0, r.Lower95, 6);
        Assert.Equal(5.0, r.Upper95, 6);
    }

    [Fact]
    public void Mean_and_stddev_match_known_values()
    {
        // {2, 4, 4, 4, 5, 5, 7, 9} → mean=5, stddev (n-1)= sqrt(32/7) ≈ 2.13809
        var r = ConfidenceAnnotator.Annotate(new[] { 2.0, 4, 4, 4, 5, 5, 7, 9 });
        Assert.True(r.IsCiValid);
        Assert.Equal(5.0, r.Mean, 6);
        Assert.Equal(Math.Sqrt(32.0 / 7.0), r.StdDev, 6);
    }

    [Fact]
    public void Ci_brackets_the_mean()
    {
        var r = ConfidenceAnnotator.Annotate(new[] { 1.0, 2.0, 3.0, 4.0, 5.0 });
        Assert.True(r.Lower95 <= r.Mean);
        Assert.True(r.Upper95 >= r.Mean);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = ConfidenceAnnotator.Annotate(new[] { 1.0, 2.0 });
        Assert.Contains("VL.cog.confidence", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { 1.0, 2.0, 3.0, 4.0, 5.0 };
        var a = ConfidenceAnnotator.Annotate(input);
        var b = ConfidenceAnnotator.Annotate(input);
        Assert.Equal(a.Mean, b.Mean);
        Assert.Equal(a.StdDev, b.StdDev);
        Assert.Equal(a.Lower95, b.Lower95);
        Assert.Equal(a.Upper95, b.Upper95);
    }
}
