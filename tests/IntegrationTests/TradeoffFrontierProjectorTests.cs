using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class TradeoffFrontierProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => TradeoffFrontierProjector.Project(null!));

    [Fact]
    public void Candidate_BlankName_Throws() =>
        Assert.Throws<ArgumentException>(() => new TradeoffCandidate("", 1, 1));

    [Fact]
    public void Project_Empty_Empty()
    {
        var report = TradeoffFrontierProjector.Project(Array.Empty<TradeoffCandidate>());
        Assert.Equal(0, report.FrontierCount);
        Assert.Contains("VL.cog.tradeoff", report.Reason);
    }

    [Fact]
    public void Project_DominatedRemoved()
    {
        var cs = new[]
        {
            new TradeoffCandidate("good", 10, 5),
            new TradeoffCandidate("bad", 5, 10), // strictly worse on both
        };
        var report = TradeoffFrontierProjector.Project(cs);
        Assert.Equal(1, report.FrontierCount);
        Assert.Equal("good", report.Frontier[0].Name);
    }

    [Fact]
    public void Project_AllOnFrontier_WhenNoneDominate()
    {
        var cs = new[]
        {
            new TradeoffCandidate("cheap", 1, 1),
            new TradeoffCandidate("rich", 10, 10),
        };
        var report = TradeoffFrontierProjector.Project(cs);
        Assert.Equal(2, report.FrontierCount);
    }

    [Fact]
    public void Project_FrontierOrderedByCostAsc()
    {
        var cs = new[]
        {
            new TradeoffCandidate("c", 5, 5),
            new TradeoffCandidate("a", 1, 1),
            new TradeoffCandidate("b", 10, 10),
        };
        var report = TradeoffFrontierProjector.Project(cs);
        Assert.Equal("a", report.Frontier[0].Name);
        Assert.Equal("c", report.Frontier[1].Name);
        Assert.Equal("b", report.Frontier[2].Name);
    }

    [Fact]
    public void Project_TieOnBoth_AllOnFrontier()
    {
        var cs = new[]
        {
            new TradeoffCandidate("a", 5, 5),
            new TradeoffCandidate("b", 5, 5),
        };
        var report = TradeoffFrontierProjector.Project(cs);
        Assert.Equal(2, report.FrontierCount);
    }

    [Fact]
    public void Project_DominatedFlagFalse()
    {
        var cs = new[]
        {
            new TradeoffCandidate("good", 10, 5),
            new TradeoffCandidate("bad", 5, 10),
        };
        var report = TradeoffFrontierProjector.Project(cs);
        var bad = report.Points.First(p => p.Name == "bad");
        Assert.False(bad.OnFrontier);
    }

    [Fact]
    public void Project_RanksOnFrontierAreSequential()
    {
        var cs = new[]
        {
            new TradeoffCandidate("a", 1, 1),
            new TradeoffCandidate("b", 5, 3),
            new TradeoffCandidate("c", 10, 10),
        };
        var report = TradeoffFrontierProjector.Project(cs);
        for (int i = 0; i < report.Frontier.Count; i++)
            Assert.Equal(i + 1, report.Frontier[i].Rank);
    }

    [Fact]
    public void Project_SinglePoint_OnFrontier()
    {
        var report = TradeoffFrontierProjector.Project(new[] { new TradeoffCandidate("solo", 1, 1) });
        Assert.Equal(1, report.FrontierCount);
    }
}
