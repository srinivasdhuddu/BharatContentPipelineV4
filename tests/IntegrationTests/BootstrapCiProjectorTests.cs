using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BootstrapCiProjectorTests
{
    [Fact]
    public void Run_DeterministicSameSeed()
    {
        var s = new[] { 1.0, 2.0, 3.0, 4.0, 5.0, 6.0 };
        var r1 = BootstrapCiProjector.Run(s, resamples: 500, confidence: 0.95, seed: 42);
        var r2 = BootstrapCiProjector.Run(s, resamples: 500, confidence: 0.95, seed: 42);
        Assert.Equal(r1.LowerBound, r2.LowerBound, 9);
        Assert.Equal(r1.UpperBound, r2.UpperBound, 9);
    }

    [Fact]
    public void Run_PointEstimateIsSampleMean()
    {
        var s = new[] { 2.0, 4.0, 6.0, 8.0 };
        var r = BootstrapCiProjector.Run(s, 100, 0.9, 1);
        Assert.Equal(5.0, r.PointEstimate, 9);
    }

    [Fact]
    public void Run_IntervalContainsTrueMean_OnLargeSample()
    {
        // Construct a deterministic synthetic sample with known mean ~50.
        var s = new double[200];
        for (int i = 0; i < 200; i++) s[i] = i * 0.5; // mean = 0.5 * 199 / 2 = 49.75
        var r = BootstrapCiProjector.Run(s, 1000, 0.95, 7);
        Assert.True(r.LowerBound <= r.PointEstimate);
        Assert.True(r.UpperBound >= r.PointEstimate);
        Assert.True(r.LowerBound <= 49.75 && 49.75 <= r.UpperBound,
            $"CI=[{r.LowerBound}, {r.UpperBound}], mean=49.75");
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => BootstrapCiProjector.Run(new[] { 1.0 }, 100, 0.95, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BootstrapCiProjector.Run(new[] { 1.0, 2.0 }, 0, 0.95, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BootstrapCiProjector.Run(new[] { 1.0, 2.0 }, 10, 0.0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BootstrapCiProjector.Run(new[] { 1.0, 2.0 }, 10, 1.0, 1));
    }
}
