using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BottleneckIdentifierTests
{
    [Fact]
    public void Identify_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => BottleneckIdentifier.Identify(null!));

    [Fact]
    public void Stage_NonPositiveCapacity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new StageMetric("x", 0, 1));

    [Fact]
    public void Stage_NegativeLoad_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new StageMetric("x", 1, -1));

    [Fact]
    public void Identify_Empty_NullBottleneck()
    {
        var report = BottleneckIdentifier.Identify(Array.Empty<StageMetric>());
        Assert.Null(report.BottleneckName);
        Assert.Contains("VL.cog.bottleneck", report.Reason);
    }

    [Fact]
    public void Identify_MaxUtilisation()
    {
        var stages = new[]
        {
            new StageMetric("a", 100, 50),  // util 0.5
            new StageMetric("b", 100, 90),  // util 0.9 ← bottleneck
        };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal("b", report.BottleneckName);
        Assert.Equal(0.9, report.BottleneckUtilisation, 5);
    }

    [Fact]
    public void Identify_HeadroomFromBottleneck()
    {
        var stages = new[] { new StageMetric("a", 100, 25) };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal(0.75, report.Headroom, 5);
    }

    [Fact]
    public void Identify_SystemThroughputIsMinCapacity()
    {
        var stages = new[]
        {
            new StageMetric("a", 100, 10),
            new StageMetric("b", 50, 10),
            new StageMetric("c", 80, 10),
        };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal(50, report.SystemThroughput, 5);
    }

    [Fact]
    public void Identify_RanksDescending()
    {
        var stages = new[]
        {
            new StageMetric("a", 100, 10),  // 0.1
            new StageMetric("b", 100, 50),  // 0.5
            new StageMetric("c", 100, 90),  // 0.9
        };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal("c", report.Rows[0].Name);
        Assert.Equal("b", report.Rows[1].Name);
        Assert.Equal("a", report.Rows[2].Name);
    }

    [Fact]
    public void Identify_TieBreakByName()
    {
        var stages = new[]
        {
            new StageMetric("zeta", 100, 50),
            new StageMetric("alpha", 100, 50),
        };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal("alpha", report.BottleneckName);
    }

    [Fact]
    public void Identify_ZeroLoad_ZeroUtil()
    {
        var stages = new[] { new StageMetric("a", 100, 0) };
        var report = BottleneckIdentifier.Identify(stages);
        Assert.Equal(0, report.BottleneckUtilisation, 5);
    }
}
