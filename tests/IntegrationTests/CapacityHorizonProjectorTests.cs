using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CapacityHorizonProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => CapacityHorizonProjector.Project(null!));

    [Fact]
    public void State_NegativeDemand_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityState(-1, 1, 100));

    [Fact]
    public void State_ZeroCapacity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityState(10, 1, 0));

    [Fact]
    public void Project_AlreadyOver_ZeroDays()
    {
        var report = CapacityHorizonProjector.Project(new CapacityState(120, 5, 100));
        Assert.Equal(0, report.DaysUntilBreach);
        Assert.True(report.WillBreach);
        Assert.Contains("VL.cog.capacity", report.Reason);
    }

    [Fact]
    public void Project_NoGrowth_NeverBreaches()
    {
        var report = CapacityHorizonProjector.Project(new CapacityState(50, 0, 100));
        Assert.Equal(-1, report.DaysUntilBreach);
        Assert.False(report.WillBreach);
    }

    [Fact]
    public void Project_NegativeGrowth_NeverBreaches()
    {
        var report = CapacityHorizonProjector.Project(new CapacityState(50, -1, 100));
        Assert.Equal(-1, report.DaysUntilBreach);
        Assert.False(report.WillBreach);
    }

    [Fact]
    public void Project_LinearBreach_Ceiling()
    {
        // (100 - 50) / 7 = 7.14 → ceil = 8
        var report = CapacityHorizonProjector.Project(new CapacityState(50, 7, 100));
        Assert.Equal(8, report.DaysUntilBreach);
        Assert.True(report.WillBreach);
    }

    [Fact]
    public void Project_ExactDivision()
    {
        // (100 - 50) / 10 = 5
        var report = CapacityHorizonProjector.Project(new CapacityState(50, 10, 100));
        Assert.Equal(5, report.DaysUntilBreach);
        Assert.Equal(100.0, report.DemandAtBreach, 5);
    }

    [Fact]
    public void Project_DemandAtBreach_Computed()
    {
        var report = CapacityHorizonProjector.Project(new CapacityState(50, 7, 100));
        // 50 + 7*8 = 106
        Assert.Equal(106.0, report.DemandAtBreach, 5);
    }
}
