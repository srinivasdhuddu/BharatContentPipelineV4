using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RiskHorizonProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RiskHorizonProjector.Project(null!));

    [Fact]
    public void Input_InvalidProbability_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiskHorizonInput(1.5, 7));

    [Fact]
    public void Input_InvalidHorizon_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiskHorizonInput(0.1, 0));

    [Fact]
    public void Input_InvalidThreshold_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RiskHorizonInput(0.1, 7, 1.5));

    [Fact]
    public void Project_ZeroProbability_ZeroRisk()
    {
        var report = RiskHorizonProjector.Project(new RiskHorizonInput(0.0, 7, 0.5));
        Assert.Equal(0.0, report.CumulativeRisk);
        Assert.False(report.CrossesThreshold);
        Assert.Equal(-1, report.AlertDay);
        Assert.Contains("VL.cog.risk", report.Reason);
    }

    [Fact]
    public void Project_FullProbability_RiskIsOne()
    {
        var report = RiskHorizonProjector.Project(new RiskHorizonInput(1.0, 7, 0.5));
        Assert.Equal(1.0, report.CumulativeRisk, 5);
        Assert.Equal(1, report.AlertDay);
        Assert.True(report.CrossesThreshold);
    }

    [Fact]
    public void Project_CumulativeMath()
    {
        // 1 - 0.9^3 = 0.271
        var report = RiskHorizonProjector.Project(new RiskHorizonInput(0.1, 3, 0.99));
        Assert.Equal(0.271, report.CumulativeRisk, 3);
        Assert.False(report.CrossesThreshold);
    }

    [Fact]
    public void Project_AlertDay_FoundCorrectly()
    {
        // 1 - 0.5^d ≥ 0.5 ⇒ d ≥ 1
        var report = RiskHorizonProjector.Project(new RiskHorizonInput(0.5, 10, 0.5));
        Assert.Equal(1, report.AlertDay);
    }

    [Fact]
    public void Project_BelowThreshold_NeverCrosses()
    {
        var report = RiskHorizonProjector.Project(new RiskHorizonInput(0.01, 5, 0.99));
        Assert.False(report.CrossesThreshold);
        Assert.Equal(-1, report.AlertDay);
    }
}
