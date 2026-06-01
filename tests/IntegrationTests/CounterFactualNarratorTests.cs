using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CounterFactualNarratorTests
{
    [Fact]
    public void Null_deltas_throws()
        => Assert.Throws<ArgumentNullException>(() => CounterFactualNarrator.Narrate(0, 0, null!));

    [Fact]
    public void Bad_topk_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => CounterFactualNarrator.Narrate(0, 0, Array.Empty<FeatureDelta>(), topK: 0));

    [Fact]
    public void Improvement_narrative()
    {
        var n = CounterFactualNarrator.Narrate(1.0, 2.0, new[]
        {
            new FeatureDelta("a", 0, 1.0),
        });
        Assert.Equal(1.0, n.TotalDelta, 9);
        Assert.Contains("improved", n.Narrative);
    }

    [Fact]
    public void Regression_narrative()
    {
        var n = CounterFactualNarrator.Narrate(2.0, 1.0, new[]
        {
            new FeatureDelta("a", 1.0, 0),
        });
        Assert.Equal(-1.0, n.TotalDelta, 9);
        Assert.Contains("regressed", n.Narrative);
    }

    [Fact]
    public void Flat_narrative()
    {
        var n = CounterFactualNarrator.Narrate(5.0, 5.0, Array.Empty<FeatureDelta>());
        Assert.Equal(0.0, n.TotalDelta);
        Assert.Contains("flat", n.Narrative);
    }

    [Fact]
    public void Top_drivers_ranked_by_abs_delta()
    {
        var n = CounterFactualNarrator.Narrate(0, 0, new[]
        {
            new FeatureDelta("small", 0,    0.1),
            new FeatureDelta("big",   0,   -5.0),
            new FeatureDelta("mid",   0,    2.0),
        }, topK: 2);
        Assert.Equal("big", n.RankedDeltas[0].Name);
        Assert.Equal("mid", n.RankedDeltas[1].Name);
        Assert.Contains("big", n.Narrative);
        Assert.Contains("mid", n.Narrative);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var n = CounterFactualNarrator.Narrate(0, 1, Array.Empty<FeatureDelta>());
        Assert.Contains("VL.cog.narrate", n.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var deltas = new[] { new FeatureDelta("a", 0, 1), new FeatureDelta("b", 0, 2) };
        var a = CounterFactualNarrator.Narrate(0, 3, deltas);
        var b = CounterFactualNarrator.Narrate(0, 3, deltas);
        Assert.Equal(a.Narrative, b.Narrative);
    }
}
