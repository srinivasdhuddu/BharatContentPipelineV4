using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MonteCarloProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => MonteCarloProjector.Project(null!));

    [Fact]
    public void Input_InvalidVolatility_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new MonteCarloInput(100, 1.5, 100, 1));

    [Fact]
    public void Input_InvalidSampleCount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new MonteCarloInput(100, 0.1, 0, 1));

    [Fact]
    public void Project_ZeroVolatility_AllSamplesEqualBaseline()
    {
        var report = MonteCarloProjector.Project(new MonteCarloInput(100, 0, 50, 42));
        Assert.Equal(100, report.Mean, 5);
        Assert.Equal(0, report.StdDev, 5);
        Assert.Contains("VL.cog.montecarlo", report.Reason);
    }

    [Fact]
    public void Project_DeterministicSeed()
    {
        var input = new MonteCarloInput(100, 0.1, 200, 12345UL);
        var a = MonteCarloProjector.Project(input);
        var b = MonteCarloProjector.Project(input);
        Assert.Equal(a.Mean, b.Mean);
        Assert.Equal(a.StdDev, b.StdDev);
        Assert.Equal(a.P5, b.P5);
        Assert.Equal(a.P95, b.P95);
    }

    [Fact]
    public void Project_DifferentSeeds_DifferentSamples()
    {
        var a = MonteCarloProjector.Project(new MonteCarloInput(100, 0.1, 200, 1UL));
        var b = MonteCarloProjector.Project(new MonteCarloInput(100, 0.1, 200, 2UL));
        Assert.NotEqual(a.Mean, b.Mean);
    }

    [Fact]
    public void Project_LargeSampleCount_MeanNearBaseline()
    {
        var report = MonteCarloProjector.Project(new MonteCarloInput(100, 0.05, 5000, 7UL));
        Assert.InRange(report.Mean, 99.5, 100.5);
    }

    [Fact]
    public void Project_PercentilesOrdered()
    {
        var report = MonteCarloProjector.Project(new MonteCarloInput(100, 0.1, 500, 42UL));
        Assert.True(report.P5 <= report.P95);
        Assert.True(report.Min <= report.P5);
        Assert.True(report.P95 <= report.Max);
    }

    [Fact]
    public void Project_ReportsCounts()
    {
        var report = MonteCarloProjector.Project(new MonteCarloInput(100, 0.1, 100, 1UL));
        Assert.Equal(100, report.SampleCount);
    }
}
