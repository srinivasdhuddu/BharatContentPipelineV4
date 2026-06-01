using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CoalitionFinderTests
{
    [Fact]
    public void Find_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => CoalitionFinder.Find(null!, 1));

    [Fact]
    public void Find_BadQuota_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CoalitionFinder.Find(new[] { new WeightedPlayer("a", 1) }, 0));

    [Fact]
    public void Player_BadWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new WeightedPlayer("a", 0));

    [Fact]
    public void Find_Infeasible()
    {
        var report = CoalitionFinder.Find(new[] { new WeightedPlayer("a", 1) }, 10);
        Assert.False(report.Feasible);
        Assert.Empty(report.Coalition);
        Assert.Contains("VL.cog.coalition", report.Reason);
    }

    [Fact]
    public void Find_SinglePlayerMeetsQuota()
    {
        var report = CoalitionFinder.Find(new[] { new WeightedPlayer("a", 10) }, 5);
        Assert.True(report.Feasible);
        Assert.Single(report.Coalition);
        Assert.Equal("a", report.Coalition[0].Name);
    }

    [Fact]
    public void Find_GreedyDescending()
    {
        // weights 5, 4, 3, 2, 1; quota 7 → pick 5 + 4 = 9
        var players = new[]
        {
            new WeightedPlayer("a", 5),
            new WeightedPlayer("b", 4),
            new WeightedPlayer("c", 3),
            new WeightedPlayer("d", 2),
            new WeightedPlayer("e", 1),
        };
        var report = CoalitionFinder.Find(players, 7);
        Assert.True(report.Feasible);
        Assert.Equal(2, report.CoalitionSize);
        Assert.Equal(9, report.CoalitionWeight, 5);
        Assert.Equal(2, report.Surplus, 5);
    }

    [Fact]
    public void Find_SharesSumToOne()
    {
        var report = CoalitionFinder.Find(new[]
        {
            new WeightedPlayer("a", 3),
            new WeightedPlayer("b", 2),
        }, 4);
        Assert.Equal(1.0, report.Coalition.Sum(m => m.Share), 5);
    }

    [Fact]
    public void Find_SortedByName()
    {
        var report = CoalitionFinder.Find(new[]
        {
            new WeightedPlayer("z", 5),
            new WeightedPlayer("a", 4),
        }, 8);
        Assert.Equal("a", report.Coalition[0].Name);
        Assert.Equal("z", report.Coalition[1].Name);
    }

    [Fact]
    public void Find_TotalWeight()
    {
        var report = CoalitionFinder.Find(new[]
        {
            new WeightedPlayer("a", 3),
            new WeightedPlayer("b", 2),
        }, 1);
        Assert.Equal(5, report.TotalWeight, 5);
    }

    [Fact]
    public void Find_QuotaExactlyMet_NoSurplus()
    {
        var report = CoalitionFinder.Find(new[]
        {
            new WeightedPlayer("a", 5),
        }, 5);
        Assert.Equal(0, report.Surplus, 5);
    }
}
