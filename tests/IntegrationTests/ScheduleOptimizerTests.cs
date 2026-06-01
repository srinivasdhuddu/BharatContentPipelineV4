using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ScheduleOptimizerTests
{
    [Fact]
    public void Plan_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ScheduleOptimizer.Plan(null!));

    [Fact]
    public void Job_InvalidDuration_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScheduleJob("a", 0, 10, 1));

    [Fact]
    public void Job_NegativeWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScheduleJob("a", 1, 10, -1));

    [Fact]
    public void Plan_Empty_ZeroMakespan()
    {
        var report = ScheduleOptimizer.Plan(Array.Empty<ScheduleJob>());
        Assert.Equal(0, report.Makespan);
        Assert.Empty(report.Rows);
        Assert.Contains("VL.cog.schedule", report.Reason);
    }

    [Fact]
    public void Plan_WSPT_RanksByWeightOverDuration()
    {
        var jobs = new[]
        {
            new ScheduleJob("low", 4, 100, 1),    // ratio 0.25
            new ScheduleJob("high", 2, 100, 10),  // ratio 5
        };
        var report = ScheduleOptimizer.Plan(jobs);
        Assert.Equal("high", report.Rows[0].Name);
        Assert.Equal("low", report.Rows[1].Name);
    }

    [Fact]
    public void Plan_CompletionTimes_Cumulative()
    {
        var jobs = new[]
        {
            new ScheduleJob("a", 3, 100, 1),
            new ScheduleJob("b", 2, 100, 1),
        };
        var report = ScheduleOptimizer.Plan(jobs);
        // Same ratio (1/3 vs 1/2) → "b" first (1/2 > 1/3)
        Assert.Equal(2.0, report.Rows[0].CompletionTime, 5);
        Assert.Equal(5.0, report.Rows[1].CompletionTime, 5);
        Assert.Equal(5.0, report.Makespan, 5);
    }

    [Fact]
    public void Plan_Lateness_Reported()
    {
        var jobs = new[]
        {
            new ScheduleJob("a", 5, 3, 2),  // completion 5, deadline 3 → lateness 2, weighted 4
        };
        var report = ScheduleOptimizer.Plan(jobs);
        Assert.Equal(2.0, report.Rows[0].Lateness, 5);
        Assert.Equal(4.0, report.Rows[0].WeightedTardiness, 5);
        Assert.Equal(1, report.LateJobCount);
    }

    [Fact]
    public void Plan_NoLateness_WhenAllOnTime()
    {
        var jobs = new[]
        {
            new ScheduleJob("a", 1, 10, 1),
            new ScheduleJob("b", 1, 10, 1),
        };
        var report = ScheduleOptimizer.Plan(jobs);
        Assert.Equal(0, report.LateJobCount);
        Assert.Equal(0.0, report.TotalWeightedTardiness, 5);
    }

    [Fact]
    public void Plan_TieBreak_ByDeadlineThenName()
    {
        var jobs = new[]
        {
            new ScheduleJob("b", 1, 5, 1),
            new ScheduleJob("a", 1, 5, 1),
        };
        var report = ScheduleOptimizer.Plan(jobs);
        Assert.Equal("a", report.Rows[0].Name);
    }

    [Fact]
    public void Plan_OrdersAreSequential()
    {
        var jobs = Enumerable.Range(0, 4).Select(i => new ScheduleJob($"j{i}", 1, 100, 1)).ToArray();
        var report = ScheduleOptimizer.Plan(jobs);
        for (int i = 0; i < report.Rows.Count; i++)
            Assert.Equal(i + 1, report.Rows[i].Order);
    }
}
