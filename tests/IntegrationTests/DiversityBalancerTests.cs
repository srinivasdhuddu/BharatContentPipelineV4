using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DiversityBalancerTests
{
    private static List<DiversityCandidate> Pool() => new()
    {
        // Two near-identical highly relevant items, one distinct moderately relevant
        new DiversityCandidate("a", relevance: 0.9,
            features: new Dictionary<string, double> { ["x"] = 1, ["y"] = 0 }),
        new DiversityCandidate("b", relevance: 0.85,
            features: new Dictionary<string, double> { ["x"] = 1, ["y"] = 0 }),
        new DiversityCandidate("c", relevance: 0.6,
            features: new Dictionary<string, double> { ["x"] = 0, ["y"] = 1 }),
    };

    [Fact]
    public void Balance_HighLambdaPicksTopRelevanceFirst()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 2, lambda: 1.0);
        Assert.Equal("a", r.Selected[0].Id);
    }

    [Fact]
    public void Balance_LowLambdaSelectsDiverseSecond()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 2, lambda: 0.5);
        Assert.Equal("a", r.Selected[0].Id);
        Assert.Equal("c", r.Selected[1].Id);
    }

    [Fact]
    public void Balance_PositionsAreOneIndexed()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 3, lambda: 0.5);
        Assert.Equal(new[] { 1, 2, 3 }, r.Selected.Select(x => x.Position));
    }

    [Fact]
    public void Balance_KCappedToPoolSize()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 100, lambda: 0.5);
        Assert.Equal(3, r.SelectedCount);
    }

    [Fact]
    public void Balance_FirstSelectedHasZeroMaxSim()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 2, lambda: 0.5);
        Assert.Equal(0, r.Selected[0].MaxSimToSelected, 6);
    }

    [Fact]
    public void Balance_MeanRelevanceMatches()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 2, lambda: 0.5);
        Assert.Equal(r.Selected.Average(x => x.Relevance), r.MeanRelevance, 6);
    }

    [Fact]
    public void Balance_ReasonContainsNamespace()
    {
        var r = DiversityBalancer.Balance(Pool(), k: 2, lambda: 0.5);
        Assert.Contains("VL.cog.diversity", r.Reason);
    }

    [Fact]
    public void Balance_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            DiversityBalancer.Balance(Array.Empty<DiversityCandidate>(), k: 1, lambda: 0.5));
    }

    [Fact]
    public void Balance_RejectsLambdaOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiversityBalancer.Balance(Pool(), k: 1, lambda: 2));
    }

    [Fact]
    public void Balance_RejectsNonPositiveK()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiversityBalancer.Balance(Pool(), k: 0, lambda: 0.5));
    }
}
