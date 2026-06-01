using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ROIClassifierTests
{
    [Fact]
    public void Negative_cost_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => ROIClassifier.Classify(1, -1));

    [Fact]
    public void NaN_value_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => ROIClassifier.Classify(double.NaN, 1));

    [Fact]
    public void Bad_policy_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new RoiPolicy(0.01, 0.005));

    [Fact]
    public void Non_positive_value_skip()
    {
        Assert.Equal(RoiBucket.Skip, ROIClassifier.Classify(0, 100).Bucket);
        Assert.Equal(RoiBucket.Skip, ROIClassifier.Classify(-5, 100).Bucket);
    }

    [Fact]
    public void Free_change_high_roi()
        => Assert.Equal(RoiBucket.HighROI, ROIClassifier.Classify(1, 0).Bucket);

    [Fact]
    public void Buckets_by_ratio_with_default_policy()
    {
        // Default: TentativeMin=0.001, HighMin=0.01.
        // ratio=0.0005 -> Tentative
        Assert.Equal(RoiBucket.Tentative, ROIClassifier.Classify(0.5, 1000).Bucket);
        // ratio=0.005 -> Standard
        Assert.Equal(RoiBucket.Standard, ROIClassifier.Classify(5.0, 1000).Bucket);
        // ratio=0.05 -> HighROI
        Assert.Equal(RoiBucket.HighROI, ROIClassifier.Classify(50.0, 1000).Bucket);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = ROIClassifier.Classify(1, 1);
        Assert.Contains("VL.cog.roi", r.Reason);
    }

    [Fact]
    public void Default_policy_echoed_when_null()
    {
        var r = ROIClassifier.Classify(1, 1);
        Assert.Same(RoiPolicy.Default, r.AppliedPolicy);
    }

    [Fact]
    public void Determinism()
    {
        var a = ROIClassifier.Classify(5.0, 100);
        var b = ROIClassifier.Classify(5.0, 100);
        Assert.Equal(a.Bucket, b.Bucket);
        Assert.Equal(a.ValuePerCostMs, b.ValuePerCostMs);
    }
}
