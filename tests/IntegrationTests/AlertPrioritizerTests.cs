using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class AlertPrioritizerTests
{
    [Fact]
    public void Prioritize_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => AlertPrioritizer.Prioritize(null!));

    [Fact]
    public void Alert_InvalidSeverity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Alert("a", -0.1, 0.5, 0.5));

    [Fact]
    public void Alert_InvalidLikelihood_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Alert("a", 0.5, 1.5, 0.5));

    [Fact]
    public void Alert_InvalidBlast_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Alert("a", 0.5, 0.5, 2.0));

    [Fact]
    public void Prioritize_Empty_Yields_Empty()
    {
        var report = AlertPrioritizer.Prioritize(Array.Empty<Alert>());
        Assert.Empty(report.Alerts);
        Assert.Contains("VL.cog.alert", report.Reason);
    }

    [Fact]
    public void Prioritize_PriorityIsProduct()
    {
        var alerts = new[] { new Alert("A", 0.5, 0.5, 0.5) };
        var report = AlertPrioritizer.Prioritize(alerts);
        Assert.Equal(0.125, report.Alerts[0].Priority, 5);
    }

    [Fact]
    public void Prioritize_OrdersDescAndRanks()
    {
        var alerts = new[]
        {
            new Alert("Lo", 0.1, 0.1, 0.1),
            new Alert("Hi", 1.0, 1.0, 1.0),
        };
        var report = AlertPrioritizer.Prioritize(alerts);
        Assert.Equal("Hi", report.Alerts[0].AlertId);
        Assert.Equal(1, report.Alerts[0].Rank);
        Assert.Equal(2, report.Alerts[1].Rank);
        Assert.Equal(1.0, report.TopPriority);
    }

    [Fact]
    public void Prioritize_TieBrokenByAlertId()
    {
        var alerts = new[]
        {
            new Alert("zebra", 0.5, 0.5, 0.5),
            new Alert("alpha", 0.5, 0.5, 0.5),
        };
        var report = AlertPrioritizer.Prioritize(alerts);
        Assert.Equal("alpha", report.Alerts[0].AlertId);
    }

    [Fact]
    public void Prioritize_ZeroFactor_ZeroPriority()
    {
        var alerts = new[] { new Alert("X", 1.0, 1.0, 0.0) };
        var report = AlertPrioritizer.Prioritize(alerts);
        Assert.Equal(0.0, report.Alerts[0].Priority);
    }
}
