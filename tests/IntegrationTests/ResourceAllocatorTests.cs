using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ResourceAllocatorTests
{
    [Fact]
    public void Allocate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ResourceAllocator.Allocate(10, null!));

    [Fact]
    public void Allocate_NegativeCapacity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ResourceAllocator.Allocate(-1, Array.Empty<ResourceDemand>()));

    [Fact]
    public void Demand_NonPositive_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceDemand("x", 0, 100));

    [Fact]
    public void Allocate_Empty_AllSlack()
    {
        var report = ResourceAllocator.Allocate(10, Array.Empty<ResourceDemand>());
        Assert.Equal(0, report.TotalAllocated);
        Assert.Equal(10, report.Slack);
        Assert.Contains("VL.cog.allocate", report.Reason);
    }

    [Fact]
    public void Allocate_ProportionalShare()
    {
        var demands = new[]
        {
            new ResourceDemand("a", 30, 1000),
            new ResourceDemand("b", 70, 1000),
        };
        var report = ResourceAllocator.Allocate(100, demands);
        var a = report.Rows.First(r => r.Name == "a");
        var b = report.Rows.First(r => r.Name == "b");
        Assert.Equal(30, a.Allocated, 5);
        Assert.Equal(70, b.Allocated, 5);
    }

    [Fact]
    public void Allocate_CapEnforced_SurplusRedistributed()
    {
        // capacity 100; demands a=50, b=50 with cap a=10
        // first round: a=50, b=50 → a clipped to 10, surplus 40 → b becomes 90
        var demands = new[]
        {
            new ResourceDemand("a", 50, 10),
            new ResourceDemand("b", 50, 1000),
        };
        var report = ResourceAllocator.Allocate(100, demands);
        var a = report.Rows.First(r => r.Name == "a");
        var b = report.Rows.First(r => r.Name == "b");
        Assert.Equal(10, a.Allocated, 5);
        Assert.True(a.Capped);
        Assert.Equal(90, b.Allocated, 5);
    }

    [Fact]
    public void Allocate_AllCapped_SlackReported()
    {
        var demands = new[]
        {
            new ResourceDemand("a", 100, 5),
            new ResourceDemand("b", 100, 5),
        };
        var report = ResourceAllocator.Allocate(1000, demands);
        Assert.Equal(10, report.TotalAllocated, 5);
        Assert.Equal(990, report.Slack, 5);
    }

    [Fact]
    public void Allocate_UnmetWhenCapped()
    {
        var demands = new[]
        {
            new ResourceDemand("a", 100, 5),
        };
        var report = ResourceAllocator.Allocate(1000, demands);
        var a = report.Rows[0];
        Assert.Equal(95, a.Unmet, 5);
    }

    [Fact]
    public void Allocate_TotalNeverExceedsCapacity()
    {
        var demands = new[]
        {
            new ResourceDemand("a", 100, 1000),
            new ResourceDemand("b", 100, 1000),
        };
        var report = ResourceAllocator.Allocate(50, demands);
        Assert.True(report.TotalAllocated <= 50 + 1e-9);
    }

    [Fact]
    public void Allocate_ZeroCapacity_NothingAllocated()
    {
        var demands = new[] { new ResourceDemand("a", 5, 100) };
        var report = ResourceAllocator.Allocate(0, demands);
        Assert.Equal(0, report.TotalAllocated, 5);
        Assert.Equal(5, report.Rows[0].Unmet, 5);
    }
}
