using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RecommendationRankerTests
{
    private static Dictionary<string, double> User() => new()
    {
        ["action"] = 1.0,
        ["drama"] = 0.5,
    };

    private static List<RecommendationItem> Items() => new()
    {
        new RecommendationItem("i1",
            new Dictionary<string, double> { ["action"] = 1, ["drama"] = 0 }, novelty: 0.1),
        new RecommendationItem("i2",
            new Dictionary<string, double> { ["action"] = 1, ["drama"] = 1 }, novelty: 0.2),
        new RecommendationItem("i3",
            new Dictionary<string, double> { ["drama"] = 1 }, novelty: 0.9),
    };

    [Fact]
    public void Rank_ProducesNRows()
    {
        var r = RecommendationRanker.Rank(User(), Items());
        Assert.Equal(3, r.Rows.Count);
    }

    [Fact]
    public void Rank_RanksAreOneIndexedAndContiguous()
    {
        var r = RecommendationRanker.Rank(User(), Items());
        Assert.Equal(new[] { 1, 2, 3 }, r.Rows.Select(x => x.Rank));
    }

    [Fact]
    public void Rank_OrderedByScoreDesc()
    {
        var r = RecommendationRanker.Rank(User(), Items());
        for (int i = 1; i < r.Rows.Count; i++)
            Assert.True(r.Rows[i - 1].Score >= r.Rows[i].Score);
    }

    [Fact]
    public void Rank_ZeroNoveltyBoostUsesPureSimilarity()
    {
        var r = RecommendationRanker.Rank(User(), Items(), noveltyBoost: 0);
        Assert.All(r.Rows, x => Assert.Equal(x.Similarity, x.Score, 6));
    }

    [Fact]
    public void Rank_FullNoveltyBoostUsesPureNovelty()
    {
        var r = RecommendationRanker.Rank(User(), Items(), noveltyBoost: 1);
        Assert.All(r.Rows, x => Assert.Equal(x.Novelty, x.Score, 6));
        Assert.Equal("i3", r.TopItem);
    }

    [Fact]
    public void Rank_SimilarityIsCosine()
    {
        var r = RecommendationRanker.Rank(User(), Items(), noveltyBoost: 0);
        var i1 = r.Rows.Single(x => x.Id == "i1");
        // user=(1,0.5), item=(1,0); dot=1; |u|=sqrt(1.25); |v|=1
        Assert.Equal(1.0 / Math.Sqrt(1.25), i1.Similarity, 6);
    }

    [Fact]
    public void Rank_ReasonContainsNamespace()
    {
        var r = RecommendationRanker.Rank(User(), Items());
        Assert.Contains("VL.cog.recommend", r.Reason);
    }

    [Fact]
    public void Rank_RejectsEmptyItems()
    {
        Assert.Throws<ArgumentException>(() =>
            RecommendationRanker.Rank(User(), Array.Empty<RecommendationItem>()));
    }

    [Fact]
    public void Rank_RejectsBoostOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RecommendationRanker.Rank(User(), Items(), noveltyBoost: 2));
    }

    [Fact]
    public void Item_RejectsNoveltyOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RecommendationItem("x", new Dictionary<string, double> { ["a"] = 1 }, novelty: -0.1));
    }
}
