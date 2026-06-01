using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class EvidenceWeightAggregatorTests
{
    [Fact]
    public void Aggregate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => EvidenceWeightAggregator.Aggregate(null!));

    [Fact]
    public void Aggregate_BadThreshold_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EvidenceWeightAggregator.Aggregate(Array.Empty<Evidence>(), -0.1));

    [Fact]
    public void Evidence_BadClaim_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Evidence("s", 2, 1, 1));

    [Fact]
    public void Evidence_BadReliability_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Evidence("s", 0, 1, 1.5));

    [Fact]
    public void Aggregate_Empty_Inconclusive()
    {
        var report = EvidenceWeightAggregator.Aggregate(Array.Empty<Evidence>());
        Assert.Equal("inconclusive", report.Verdict);
        Assert.Contains("VL.cog.evidence", report.Reason);
    }

    [Fact]
    public void Aggregate_StrongSupport()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", +1, 1, 1),
            new Evidence("s2", +1, 1, 1),
        });
        Assert.Equal("supports", report.Verdict);
        Assert.Equal(1.0, report.Score, 5);
    }

    [Fact]
    public void Aggregate_StrongRefute()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", -1, 1, 1),
        });
        Assert.Equal("refutes", report.Verdict);
    }

    [Fact]
    public void Aggregate_BalancedInconclusive()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", +1, 1, 1),
            new Evidence("s2", -1, 1, 1),
        });
        Assert.Equal("inconclusive", report.Verdict);
        Assert.Equal(0, report.Score, 5);
    }

    [Fact]
    public void Aggregate_ReliabilityDiscounts()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", +1, 10, 0.1), // eff 1
            new Evidence("s2", -1, 1, 1.0),  // eff 1
        });
        Assert.Equal(0, report.Score, 5);
    }

    [Fact]
    public void Aggregate_AllZeroWeight_Inconclusive()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", +1, 0, 1),
        });
        Assert.Equal("inconclusive", report.Verdict);
    }

    [Fact]
    public void Aggregate_TotalEffectiveWeight()
    {
        var report = EvidenceWeightAggregator.Aggregate(new[]
        {
            new Evidence("s1", +1, 2, 0.5),
            new Evidence("s2", -1, 2, 0.5),
        });
        Assert.Equal(2, report.TotalEffectiveWeight, 5);
    }
}
