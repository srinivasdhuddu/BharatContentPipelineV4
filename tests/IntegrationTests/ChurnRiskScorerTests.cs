using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChurnRiskScorerTests
{
    [Fact]
    public void Score_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ChurnRiskScorer.Score(null!));

    [Fact]
    public void Subscriber_BadFeature_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChurnSubscriber("a", 1.5, 0, 0, 0));

    [Fact]
    public void Weights_NegativeWeight_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChurnFeatureWeights(-1, 1, 1, 1));

    [Fact]
    public void Score_AllZeroWeights_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            ChurnRiskScorer.Score(new[] { new ChurnSubscriber("a", 0.5, 0.5, 0.5, 0.5) }, new ChurnFeatureWeights(0, 0, 0, 0)));

    [Fact]
    public void Score_Empty_NoRows()
    {
        var report = ChurnRiskScorer.Score(Array.Empty<ChurnSubscriber>());
        Assert.Equal(0, report.SubscriberCount);
        Assert.Contains("VL.cog.churnrisk", report.Reason);
    }

    [Fact]
    public void Score_PerfectFeatures_LowRisk()
    {
        var report = ChurnRiskScorer.Score(new[]
        {
            new ChurnSubscriber("a", 1, 1, 1, 1),
        });
        Assert.Equal(0, report.Rows[0].Risk, 5);
        Assert.Equal("low", report.Rows[0].Band);
    }

    [Fact]
    public void Score_ZeroFeatures_HighRisk()
    {
        var report = ChurnRiskScorer.Score(new[]
        {
            new ChurnSubscriber("a", 0, 0, 0, 0),
        });
        Assert.Equal(1, report.Rows[0].Risk, 5);
        Assert.Equal("high", report.Rows[0].Band);
    }

    [Fact]
    public void Score_BandCounts()
    {
        var report = ChurnRiskScorer.Score(new[]
        {
            new ChurnSubscriber("safe", 1, 1, 1, 1),
            new ChurnSubscriber("danger", 0, 0, 0, 0),
            new ChurnSubscriber("mid", 0.5, 0.5, 0.5, 0.5),
        });
        Assert.Equal(1, report.LowCount);
        Assert.Equal(1, report.MediumCount);
        Assert.Equal(1, report.HighCount);
    }

    [Fact]
    public void Score_OrderedByRiskDesc()
    {
        var report = ChurnRiskScorer.Score(new[]
        {
            new ChurnSubscriber("safe", 1, 1, 1, 1),
            new ChurnSubscriber("danger", 0, 0, 0, 0),
        });
        Assert.Equal("danger", report.Rows[0].Id);
        Assert.Equal("safe", report.Rows[1].Id);
    }

    [Fact]
    public void Score_WeightedFeature()
    {
        // Only Recency matters; Recency=0 → risk 1, Recency=1 → risk 0.
        var weights = new ChurnFeatureWeights(1, 0, 0, 0);
        var report = ChurnRiskScorer.Score(new[]
        {
            new ChurnSubscriber("a", 0, 1, 1, 1),
        }, weights);
        Assert.Equal(1, report.Rows[0].Risk, 5);
    }
}
