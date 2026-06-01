using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChaosBudgetPlannerTests
{
    [Fact]
    public void Plan_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ChaosBudgetPlanner.Plan(null!, 100));

    [Fact]
    public void Plan_BadBudget_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ChaosBudgetPlanner.Plan(Array.Empty<BurnSample>(), 0));

    [Fact]
    public void Sample_NegativeStep_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BurnSample(-1, 0));

    [Fact]
    public void Sample_NegativeBurn_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BurnSample(0, -1));

    [Fact]
    public void Plan_NoSamples_Intact()
    {
        var report = ChaosBudgetPlanner.Plan(Array.Empty<BurnSample>(), 100);
        Assert.Equal(100, report.Remaining, 5);
        Assert.False(report.Exhausted);
        Assert.Contains("VL.cog.chaosbudget", report.Reason);
    }

    [Fact]
    public void Plan_RemainingComputed()
    {
        var report = ChaosBudgetPlanner.Plan(new[]
        {
            new BurnSample(0, 10),
            new BurnSample(1, 20),
            new BurnSample(2, 5),
        }, budgetMinutes: 100);
        Assert.Equal(35, report.TotalBurned, 5);
        Assert.Equal(65, report.Remaining, 5);
    }

    [Fact]
    public void Plan_BurnRateComputed()
    {
        var report = ChaosBudgetPlanner.Plan(new[]
        {
            new BurnSample(0, 10),
            new BurnSample(1, 10),
        }, 100);
        Assert.Equal(10, report.BurnRatePerStep, 5);
    }

    [Fact]
    public void Plan_Exhausted()
    {
        var report = ChaosBudgetPlanner.Plan(new[]
        {
            new BurnSample(0, 50),
            new BurnSample(1, 60),
        }, 100);
        Assert.True(report.Exhausted);
        Assert.True(report.Remaining <= 0);
    }

    [Fact]
    public void Plan_EtaInfWhenZeroBurn()
    {
        var report = ChaosBudgetPlanner.Plan(new[]
        {
            new BurnSample(0, 0),
            new BurnSample(1, 0),
        }, 100);
        Assert.True(double.IsPositiveInfinity(report.DepletionEtaSteps));
    }

    [Fact]
    public void Plan_RowsCumulative()
    {
        var report = ChaosBudgetPlanner.Plan(new[]
        {
            new BurnSample(0, 5),
            new BurnSample(1, 5),
            new BurnSample(2, 5),
        }, 100);
        Assert.Equal(5, report.Rows[0].Cumulative, 5);
        Assert.Equal(10, report.Rows[1].Cumulative, 5);
        Assert.Equal(15, report.Rows[2].Cumulative, 5);
    }
}
