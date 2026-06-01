using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DisputeResolverTests
{
    [Fact]
    public void Resolve_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DisputeResolver.Resolve(null!));

    [Fact]
    public void Opinion_NegativeWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Opinion("v", 1, -1, true));

    [Fact]
    public void Resolve_AllAbstain_Unresolved()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("v1", 0, 1, false),
            new Opinion("v2", 0, 1, false),
        });
        Assert.False(report.Resolved);
        Assert.Equal(2, report.AbstainCount);
        Assert.Contains("VL.cog.dispute", report.Reason);
    }

    [Fact]
    public void Resolve_Empty_Unresolved()
    {
        var report = DisputeResolver.Resolve(Array.Empty<Opinion>());
        Assert.False(report.Resolved);
    }

    [Fact]
    public void Resolve_EqualWeights_PicksMedian()
    {
        // values 1,2,3 with weight 1 each → median 2
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 1, 1, true),
            new Opinion("b", 2, 1, true),
            new Opinion("c", 3, 1, true),
        });
        Assert.True(report.Resolved);
        Assert.Equal(2, report.ResolvedValue, 5);
    }

    [Fact]
    public void Resolve_HeavyWeightDominates()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 1, 1, true),
            new Opinion("b", 100, 10, true),
        });
        Assert.Equal(100, report.ResolvedValue, 5);
    }

    [Fact]
    public void Resolve_Dispersion()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 0, 1, true),
            new Opinion("b", 5, 1, true),
            new Opinion("c", 10, 1, true),
        });
        Assert.Equal(10, report.Dispersion, 5);
    }

    [Fact]
    public void Resolve_AbstainCount()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 1, 1, true),
            new Opinion("b", 0, 1, false),
        });
        Assert.Equal(1, report.ParticipantCount);
        Assert.Equal(1, report.AbstainCount);
    }

    [Fact]
    public void Resolve_TotalWeight()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 1, 2, true),
            new Opinion("b", 2, 3, true),
        });
        Assert.Equal(5, report.TotalWeight, 5);
    }

    [Fact]
    public void Resolve_ZeroWeightExcluded()
    {
        var report = DisputeResolver.Resolve(new[]
        {
            new Opinion("a", 1, 0, true),
            new Opinion("b", 2, 1, true),
        });
        Assert.Equal(1, report.ParticipantCount);
        Assert.Equal(2, report.ResolvedValue, 5);
    }
}
