using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SensitivityAnalyzerTests
{
    [Fact]
    public void Analyze_NullProbes_Throws() =>
        Assert.Throws<ArgumentNullException>(() => SensitivityAnalyzer.Analyze(100, null!));

    [Fact]
    public void Probe_ZeroDelta_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SensitivityProbe("x", 1, 0, 100));

    [Fact]
    public void Analyze_Empty_Yields_Empty()
    {
        var report = SensitivityAnalyzer.Analyze(100, Array.Empty<SensitivityProbe>());
        Assert.Empty(report.Rows);
        Assert.Contains("VL.cog.sensitivity", report.Reason);
    }

    [Fact]
    public void Analyze_FiniteDifference_Sensitivity()
    {
        // Y0=100, x0=10, Δx=1, Y1=110 → ΔY/Δx=10
        var probes = new[] { new SensitivityProbe("x", 10, 1, 110) };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal(10.0, report.Rows[0].Sensitivity, 5);
        Assert.Equal(10.0, report.Rows[0].OutputDelta, 5);
    }

    [Fact]
    public void Analyze_ElasticityMath()
    {
        // (ΔY/Y0) / (Δx/x0) = (10/100) / (1/10) = 0.1 / 0.1 = 1
        var probes = new[] { new SensitivityProbe("x", 10, 1, 110) };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal(1.0, report.Rows[0].Elasticity, 5);
    }

    [Fact]
    public void Analyze_RanksByElasticity()
    {
        var probes = new[]
        {
            new SensitivityProbe("low", 10, 1, 101),       // elasticity ≈ 0.1
            new SensitivityProbe("high", 10, 1, 150),      // elasticity ≈ 5
        };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal("high", report.Rows[0].InputName);
        Assert.Equal("high", report.MostSensitiveInput);
    }

    [Fact]
    public void Analyze_ZeroBaselineX_ElasticityZero()
    {
        var probes = new[] { new SensitivityProbe("x", 0, 1, 110) };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal(0.0, report.Rows[0].Elasticity);
    }

    [Fact]
    public void Analyze_ZeroBaselineY_ElasticityZero()
    {
        var probes = new[] { new SensitivityProbe("x", 10, 1, 5) };
        var report = SensitivityAnalyzer.Analyze(0, probes);
        Assert.Equal(0.0, report.Rows[0].Elasticity);
    }

    [Fact]
    public void Analyze_NegativeDelta_NegativeSensitivity()
    {
        var probes = new[] { new SensitivityProbe("x", 10, -1, 90) };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal(10.0, report.Rows[0].Sensitivity, 5); // (-10)/(-1) = 10
    }

    [Fact]
    public void Analyze_RanksAreSequential()
    {
        var probes = new[]
        {
            new SensitivityProbe("a", 10, 1, 105),
            new SensitivityProbe("b", 10, 1, 115),
        };
        var report = SensitivityAnalyzer.Analyze(100, probes);
        Assert.Equal(1, report.Rows[0].Rank);
        Assert.Equal(2, report.Rows[1].Rank);
    }
}
