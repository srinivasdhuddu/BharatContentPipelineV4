using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class WeeklyBriefProjectorTests
{
    [Fact]
    public void Project_NullCurrent_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            WeeklyBriefProjector.Project(null!, new WeeklySnapshot(0, 0, 0)));

    [Fact]
    public void Project_NullPrior_Throws() =>
        Assert.Throws<ArgumentNullException>(() =>
            WeeklyBriefProjector.Project(new WeeklySnapshot(0, 0, 0), null!));

    [Fact]
    public void Snapshot_NegativeIncident_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new WeeklySnapshot(0, -1, 0));

    [Fact]
    public void Project_AllImproving()
    {
        var brief = WeeklyBriefProjector.Project(
            new WeeklySnapshot(110, 2, 0),
            new WeeklySnapshot(100, 5, 1));
        Assert.Equal(WeeklyDirection.Improving, brief.Direction);
        Assert.Equal(3, brief.ImprovingSignals);
        Assert.Equal(0, brief.DegradingSignals);
        Assert.Contains("VL.cog.brief", brief.Reason);
    }

    [Fact]
    public void Project_AllDegrading()
    {
        var brief = WeeklyBriefProjector.Project(
            new WeeklySnapshot(80, 10, 5),
            new WeeklySnapshot(100, 5, 1));
        Assert.Equal(WeeklyDirection.Degrading, brief.Direction);
        Assert.Equal(3, brief.DegradingSignals);
    }

    [Fact]
    public void Project_NoChange_Steady()
    {
        var snap = new WeeklySnapshot(100, 5, 1);
        var brief = WeeklyBriefProjector.Project(snap, snap);
        Assert.Equal(WeeklyDirection.Steady, brief.Direction);
        Assert.Equal(0, brief.ImprovingSignals);
        Assert.Equal(0, brief.DegradingSignals);
        Assert.Equal(0, brief.IncidentDelta);
    }

    [Fact]
    public void Project_Mixed_Steady()
    {
        var brief = WeeklyBriefProjector.Project(
            new WeeklySnapshot(110, 10, 1),
            new WeeklySnapshot(100, 5, 1));
        // throughput up (+1), incidents up (-1), breaches eq (0) -> tie steady
        Assert.Equal(WeeklyDirection.Steady, brief.Direction);
    }

    [Fact]
    public void Project_DeltasComputedCorrectly()
    {
        var brief = WeeklyBriefProjector.Project(
            new WeeklySnapshot(150, 3, 0),
            new WeeklySnapshot(100, 5, 2));
        Assert.Equal(50.0, brief.ThroughputDelta);
        Assert.Equal(-2, brief.IncidentDelta);
        Assert.Equal(-2, brief.SLABreachDelta);
    }

    [Fact]
    public void Project_ImprovingMajority()
    {
        var brief = WeeklyBriefProjector.Project(
            new WeeklySnapshot(110, 4, 1),
            new WeeklySnapshot(100, 5, 1));
        // throughput up, incidents down, breaches eq -> 2 vs 0
        Assert.Equal(WeeklyDirection.Improving, brief.Direction);
    }
}
