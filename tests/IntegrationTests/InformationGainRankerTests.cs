using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class InformationGainRankerTests
{
    private static FeatureSample S(string a, string b, string target) =>
        new(new Dictionary<string, string> { ["A"] = a, ["B"] = b }, target);

    [Fact]
    public void Rank_PerfectFeature_FullEntropyGain()
    {
        // A perfectly predicts target.
        var s = new[]
        {
            S("x", "p", "y"),
            S("x", "q", "y"),
            S("z", "p", "n"),
            S("z", "q", "n"),
        };

        var r = InformationGainRanker.Rank(s, new[] { "A", "B" });

        Assert.Equal("A", r.TopFeature);
        var aRow = r.Rankings.Single(x => x.Feature == "A");
        Assert.Equal(1.0, aRow.InformationGain, 6);
        Assert.Contains("VL.cog.gain", r.Reason);
    }

    [Fact]
    public void Rank_UselessFeature_ZeroGain()
    {
        var s = new[]
        {
            S("x", "p", "y"),
            S("x", "p", "n"),
            S("x", "p", "y"),
            S("x", "p", "n"),
        };

        var r = InformationGainRanker.Rank(s, new[] { "A" });

        Assert.Equal(0.0, r.Rankings[0].InformationGain, 6);
    }

    [Fact]
    public void Rank_BaseEntropyMatchesTargetEntropy()
    {
        var s = new[]
        {
            S("x", "p", "y"),
            S("x", "p", "n"),
        };

        var r = InformationGainRanker.Rank(s, new[] { "A" });

        Assert.Equal(1.0, r.BaseEntropy, 6);
    }

    [Fact]
    public void Rank_GainRatioHandlesSplitInfo()
    {
        var s = new[]
        {
            S("x", "p", "y"),
            S("z", "q", "n"),
        };

        var r = InformationGainRanker.Rank(s, new[] { "A" });

        Assert.True(r.Rankings[0].SplitInfo > 0);
        Assert.InRange(r.Rankings[0].GainRatio, 0, 1.0 + 1e-9);
    }

    [Fact]
    public void Rank_OrdersByDescendingGain()
    {
        var s = new[]
        {
            S("x", "p", "y"),
            S("x", "q", "y"),
            S("z", "p", "n"),
            S("z", "q", "n"),
        };

        var r = InformationGainRanker.Rank(s, new[] { "B", "A" });

        Assert.Equal("A", r.Rankings[0].Feature);
        Assert.True(r.Rankings[0].InformationGain >= r.Rankings[1].InformationGain);
    }

    [Fact]
    public void Rank_SampleCountReported()
    {
        var s = new[] { S("x", "p", "y"), S("z", "q", "n") };
        var r = InformationGainRanker.Rank(s, new[] { "A" });
        Assert.Equal(2, r.SampleCount);
    }

    [Fact]
    public void Rank_MissingFeatureValue_Throws()
    {
        var s = new[]
        {
            new FeatureSample(new Dictionary<string, string> { ["A"] = "x" }, "y"),
        };

        Assert.Throws<ArgumentException>(() =>
            InformationGainRanker.Rank(s, new[] { "B" }));
    }

    [Fact]
    public void Rank_EmptySamples_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            InformationGainRanker.Rank(Array.Empty<FeatureSample>(), new[] { "A" }));
    }

    [Fact]
    public void Rank_EmptyFeatures_Throws()
    {
        var s = new[] { S("x", "p", "y") };
        Assert.Throws<ArgumentException>(() =>
            InformationGainRanker.Rank(s, Array.Empty<string>()));
    }

    [Fact]
    public void Rank_NullArgs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            InformationGainRanker.Rank(null!, new[] { "A" }));
        Assert.Throws<ArgumentNullException>(() =>
            InformationGainRanker.Rank(new[] { S("x", "p", "y") }, null!));
    }
}
