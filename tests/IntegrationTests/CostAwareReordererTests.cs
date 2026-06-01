using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CostAwareReordererTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => CostAwareReorderer.Reorder(null!));

    [Fact]
    public void Negative_cost_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => CostAwareReorderer.Reorder(new[] { new CostAwareJob("x", 1, -1) }));

    [Fact]
    public void Empty_yields_empty_report()
    {
        var r = CostAwareReorderer.Reorder(Array.Empty<CostAwareJob>());
        Assert.Empty(r.Ordered);
    }

    [Fact]
    public void Higher_ratio_runs_first()
    {
        var r = CostAwareReorderer.Reorder(new[]
        {
            new CostAwareJob("expensive", 10.0, 1000),  // ratio 0.01
            new CostAwareJob("cheap",     5.0,  100),   // ratio 0.05 -> first
        });
        Assert.Equal("cheap", r.Ordered[0].Name);
        Assert.Equal("expensive", r.Ordered[1].Name);
    }

    [Fact]
    public void Free_jobs_first()
    {
        var r = CostAwareReorderer.Reorder(new[]
        {
            new CostAwareJob("paid", 10.0, 1),
            new CostAwareJob("free", 1.0,  0),
        });
        Assert.Equal("free", r.Ordered[0].Name);
    }

    [Fact]
    public void Rank_is_zero_indexed_dense()
    {
        var r = CostAwareReorderer.Reorder(new[]
        {
            new CostAwareJob("a", 1, 1),
            new CostAwareJob("b", 2, 1),
            new CostAwareJob("c", 3, 1),
        });
        Assert.Equal(0, r.Ordered[0].Rank);
        Assert.Equal(1, r.Ordered[1].Rank);
        Assert.Equal(2, r.Ordered[2].Rank);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = CostAwareReorderer.Reorder(new[] { new CostAwareJob("x", 1, 1) });
        Assert.Contains("VL.cog.cost-reorder", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new CostAwareJob("a", 1, 1), new CostAwareJob("b", 2, 1) };
        var a = CostAwareReorderer.Reorder(input);
        var b = CostAwareReorderer.Reorder(input);
        Assert.Equal(a.Ordered[0].Name, b.Ordered[0].Name);
    }
}
