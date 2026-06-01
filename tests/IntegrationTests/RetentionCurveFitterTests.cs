using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RetentionCurveFitterTests
{
    [Fact]
    public void Fit_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RetentionCurveFitter.Fit(null!));

    [Fact]
    public void Sample_NegT_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetentionSample(-1, 0.5));

    [Fact]
    public void Sample_BadRetention_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetentionSample(0, 0));

    [Fact]
    public void Fit_TooFew_NotFitted()
    {
        var report = RetentionCurveFitter.Fit(new[] { new RetentionSample(0, 1) });
        Assert.False(report.Fitted);
        Assert.Contains("VL.cog.retention", report.Reason);
    }

    [Fact]
    public void Fit_DegenerateT_NotFitted()
    {
        var report = RetentionCurveFitter.Fit(new[]
        {
            new RetentionSample(5, 0.9),
            new RetentionSample(5, 0.5),
        });
        Assert.False(report.Fitted);
    }

    [Fact]
    public void Fit_PerfectExponential()
    {
        // r(t) = 1 * exp(-0.1 * t)
        double lambda = 0.1;
        var samples = Enumerable.Range(0, 10)
            .Select(t => new RetentionSample(t, Math.Exp(-lambda * t)))
            .ToArray();
        var report = RetentionCurveFitter.Fit(samples);
        Assert.True(report.Fitted);
        Assert.Equal(0.1, report.Lambda, 4);
        Assert.Equal(1.0, report.R0, 4);
        Assert.True(report.RSquared > 0.999);
    }

    [Fact]
    public void Fit_HalfLife()
    {
        double lambda = Math.Log(2); // half-life 1
        var samples = Enumerable.Range(0, 5)
            .Select(t => new RetentionSample(t, Math.Exp(-lambda * t)))
            .ToArray();
        var report = RetentionCurveFitter.Fit(samples);
        Assert.Equal(1.0, report.HalfLife, 3);
    }

    [Fact]
    public void Fit_NoDecay_HalfLifeNaN()
    {
        // r(t) constant 0.5 → slope ≈ 0 → lambda ≈ 0 → halfLife NaN
        var samples = new[]
        {
            new RetentionSample(0, 0.5),
            new RetentionSample(1, 0.5),
            new RetentionSample(2, 0.5),
        };
        var report = RetentionCurveFitter.Fit(samples);
        Assert.True(double.IsNaN(report.HalfLife));
    }

    [Fact]
    public void Fit_SampleCount()
    {
        var samples = new[]
        {
            new RetentionSample(0, 1),
            new RetentionSample(1, 0.5),
            new RetentionSample(2, 0.25),
        };
        var report = RetentionCurveFitter.Fit(samples);
        Assert.Equal(3, report.SampleCount);
    }

    [Fact]
    public void Fit_RSquaredInRange()
    {
        var samples = new[]
        {
            new RetentionSample(0, 1),
            new RetentionSample(1, 0.6),
            new RetentionSample(2, 0.4),
            new RetentionSample(3, 0.2),
        };
        var report = RetentionCurveFitter.Fit(samples);
        Assert.True(report.RSquared <= 1.0);
    }
}
