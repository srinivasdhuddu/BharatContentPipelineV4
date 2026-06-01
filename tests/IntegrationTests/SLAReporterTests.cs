using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SLAReporterTests
{
    [Fact]
    public void Report_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => SLAReporter.Report(null!));

    [Fact]
    public void Window_NegativeUptime_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SLAWindow(-1, 0, 0.99));

    [Fact]
    public void Window_InvalidTarget_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SLAWindow(100, 0, 1.5));

    [Fact]
    public void Report_PerfectUptime_NoBreach()
    {
        var report = SLAReporter.Report(new SLAWindow(1000, 0, 0.99));
        Assert.Equal(1.0, report.ActualUptime);
        Assert.False(report.Breached);
        Assert.Contains("VL.cog.sla", report.Reason);
    }

    [Fact]
    public void Report_BelowTarget_Breached()
    {
        var report = SLAReporter.Report(new SLAWindow(900, 100, 0.99));
        Assert.Equal(0.9, report.ActualUptime, 5);
        Assert.True(report.Breached);
    }

    [Fact]
    public void Report_BurnRate_GreaterThanOne_WhenOverBudget()
    {
        // budget = 0.01 * 1000 = 10; consumed = 100 -> burn = 10
        var report = SLAReporter.Report(new SLAWindow(900, 100, 0.99));
        Assert.Equal(10.0, report.BurnRate, 5);
    }

    [Fact]
    public void Report_ZeroTotal_Defaults()
    {
        var report = SLAReporter.Report(new SLAWindow(0, 0, 0.99));
        Assert.Equal(0, report.TotalMinutes);
        Assert.Equal(1.0, report.ActualUptime);
    }

    [Fact]
    public void Report_ZeroBudget_PositiveDowntime_Infinite()
    {
        var report = SLAReporter.Report(new SLAWindow(900, 100, 1.0));
        Assert.True(double.IsPositiveInfinity(report.BurnRate));
        Assert.True(report.Breached);
    }

    [Fact]
    public void Report_ZeroBudget_ZeroDowntime_NoBurn()
    {
        var report = SLAReporter.Report(new SLAWindow(1000, 0, 1.0));
        Assert.Equal(0.0, report.BurnRate);
        Assert.False(report.Breached);
    }
}
