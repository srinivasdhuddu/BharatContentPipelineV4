using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ScoreAttributionTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => ScoreAttribution.Attribute(null!));

    [Fact]
    public void Empty_features_score_equals_bias()
    {
        var r = ScoreAttribution.Attribute(Array.Empty<AttributionFeature>(), bias: 0.7);
        Assert.Empty(r.Rows);
        Assert.Equal(0.7, r.Score);
        Assert.Equal(0.7, r.Bias);
    }

    [Fact]
    public void Score_equals_weighted_sum_plus_bias()
    {
        var r = ScoreAttribution.Attribute(new[]
        {
            new AttributionFeature("a", 2.0, 0.5),  // 1.0
            new AttributionFeature("b", 3.0, 1.0),  // 3.0
        }, bias: 0.5);
        Assert.Equal(4.5, r.Score, 9);
    }

    [Fact]
    public void Sign_preserved_in_signed_contribution()
    {
        var r = ScoreAttribution.Attribute(new[]
        {
            new AttributionFeature("up",   1.0, 1.0),
            new AttributionFeature("down", 1.0, -1.0),
        });
        var up   = Array.Find(System.Linq.Enumerable.ToArray(r.Rows), x => x.Name == "up")!;
        var down = Array.Find(System.Linq.Enumerable.ToArray(r.Rows), x => x.Name == "down")!;
        Assert.True(up.SignedContribution > 0);
        Assert.True(down.SignedContribution < 0);
    }

    [Fact]
    public void Ranked_by_absolute_contribution()
    {
        var r = ScoreAttribution.Attribute(new[]
        {
            new AttributionFeature("small", 0.1, 1.0),
            new AttributionFeature("big",  -5.0, 1.0),
            new AttributionFeature("mid",   2.0, 1.0),
        });
        Assert.Equal("big", r.Rows[0].Name);
        Assert.Equal("mid", r.Rows[1].Name);
        Assert.Equal("small", r.Rows[2].Name);
    }

    [Fact]
    public void Share_pcts_sum_to_100_when_nonzero()
    {
        var r = ScoreAttribution.Attribute(new[]
        {
            new AttributionFeature("a", 1.0, 1.0),
            new AttributionFeature("b", -1.0, 1.0),
        });
        var total = 0.0;
        foreach (var row in r.Rows) total += row.SharePct;
        Assert.Equal(100.0, total, 6);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = ScoreAttribution.Attribute(new[] { new AttributionFeature("a", 1, 1) });
        Assert.Contains("VL.cog.attribution", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[]
        {
            new AttributionFeature("a", 1, 1),
            new AttributionFeature("b", 2, 1),
        };
        var a = ScoreAttribution.Attribute(input, 0.5);
        var b = ScoreAttribution.Attribute(input, 0.5);
        Assert.Equal(a.Score, b.Score);
    }
}
