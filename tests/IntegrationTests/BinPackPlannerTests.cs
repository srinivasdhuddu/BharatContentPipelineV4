using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BinPackPlannerTests
{
    [Fact]
    public void Plan_NullItems_Throws() =>
        Assert.Throws<ArgumentNullException>(() => BinPackPlanner.Plan(10, null!));

    [Fact]
    public void Plan_NonPositiveCapacity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => BinPackPlanner.Plan(0, Array.Empty<PackItem>()));

    [Fact]
    public void Item_NonPositiveSize_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PackItem("x", 0));

    [Fact]
    public void Plan_Empty_ZeroBins()
    {
        var report = BinPackPlanner.Plan(10, Array.Empty<PackItem>());
        Assert.Equal(0, report.BinCount);
        Assert.Empty(report.Bins);
        Assert.Contains("VL.cog.binpack", report.Reason);
    }

    [Fact]
    public void Plan_FFD_FitsIntoOneBin()
    {
        var items = new[]
        {
            new PackItem("a", 4),
            new PackItem("b", 3),
            new PackItem("c", 2),
        };
        var report = BinPackPlanner.Plan(10, items);
        Assert.Equal(1, report.BinCount);
        Assert.Equal(9, report.Bins[0].Used, 5);
        Assert.Equal(1, report.Bins[0].Remaining, 5);
    }

    [Fact]
    public void Plan_FFD_OpensSecondBin()
    {
        var items = new[]
        {
            new PackItem("a", 6),
            new PackItem("b", 6),
        };
        var report = BinPackPlanner.Plan(10, items);
        Assert.Equal(2, report.BinCount);
    }

    [Fact]
    public void Plan_OversizeRejected()
    {
        var items = new[]
        {
            new PackItem("big", 100),
            new PackItem("ok", 5),
        };
        var report = BinPackPlanner.Plan(10, items);
        Assert.Single(report.Oversize);
        Assert.Equal("big", report.Oversize[0]);
        Assert.Equal(1, report.BinCount);
    }

    [Fact]
    public void Plan_DescendingSizeOrder()
    {
        var items = new[]
        {
            new PackItem("small", 1),
            new PackItem("big", 9),
        };
        var report = BinPackPlanner.Plan(10, items);
        // big placed first → bin 0
        var bigPlace = report.Placements.First(p => p.Name == "big");
        Assert.Equal(0, bigPlace.BinIndex);
    }

    [Fact]
    public void Plan_UtilisationComputed()
    {
        var items = new[] { new PackItem("a", 5) };
        var report = BinPackPlanner.Plan(10, items);
        Assert.Equal(0.5, report.UtilisationRatio, 5);
    }

    [Fact]
    public void Plan_DeterministicTieBreak()
    {
        var items = new[]
        {
            new PackItem("b", 5),
            new PackItem("a", 5),
        };
        var r1 = BinPackPlanner.Plan(10, items);
        var r2 = BinPackPlanner.Plan(10, items);
        Assert.Equal(r1.Placements.Select(p => p.Name), r2.Placements.Select(p => p.Name));
        Assert.Equal("a", r1.Placements[0].Name);
    }
}
