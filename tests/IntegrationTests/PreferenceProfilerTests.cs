using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PreferenceProfilerTests
{
    private static List<PreferenceInteraction> Sample() => new()
    {
        new PreferenceInteraction("action", weight: 2, signal: 0.9),
        new PreferenceInteraction("action", weight: 1, signal: 0.6),
        new PreferenceInteraction("comedy", weight: 3, signal: 0.4),
        new PreferenceInteraction("drama", weight: 1, signal: 1.0),
    };

    [Fact]
    public void Profile_AffinityIsWeightedAverage()
    {
        var r = PreferenceProfiler.Profile(Sample());
        var action = r.Rows.Single(x => x.Feature == "action");
        Assert.Equal((2 * 0.9 + 1 * 0.6) / 3.0, action.Affinity, 6);
    }

    [Fact]
    public void Profile_RowsOrderedByAffinityDesc()
    {
        var r = PreferenceProfiler.Profile(Sample());
        for (int i = 1; i < r.Rows.Count; i++)
            Assert.True(r.Rows[i - 1].Affinity >= r.Rows[i].Affinity);
    }

    [Fact]
    public void Profile_TopFeatureIsHighestAffinity()
    {
        var r = PreferenceProfiler.Profile(Sample());
        Assert.Equal("drama", r.TopFeature);
        Assert.Equal(1.0, r.TopAffinity, 6);
    }

    [Fact]
    public void Profile_FeatureCountAndInteractionCount()
    {
        var r = PreferenceProfiler.Profile(Sample());
        Assert.Equal(4, r.InteractionCount);
        Assert.Equal(3, r.FeatureCount);
    }

    [Fact]
    public void Profile_TotalWeightSums()
    {
        var r = PreferenceProfiler.Profile(Sample());
        Assert.Equal(7, r.TotalWeight, 6);
    }

    [Fact]
    public void Profile_ZeroWeightYieldsZeroAffinity()
    {
        var r = PreferenceProfiler.Profile(new[]
        {
            new PreferenceInteraction("a", 0, 0.5),
            new PreferenceInteraction("b", 1, 0.7),
        });
        Assert.Equal(0, r.Rows.Single(x => x.Feature == "a").Affinity, 6);
    }

    [Fact]
    public void Profile_ReasonContainsNamespace()
    {
        var r = PreferenceProfiler.Profile(Sample());
        Assert.Contains("VL.cog.preference", r.Reason);
    }

    [Fact]
    public void Profile_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            PreferenceProfiler.Profile(Array.Empty<PreferenceInteraction>()));
    }

    [Fact]
    public void Interaction_RejectsSignalOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PreferenceInteraction("a", 1, 1.5));
    }

    [Fact]
    public void Interaction_RejectsNegativeWeight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PreferenceInteraction("a", -1, 0.5));
    }
}
