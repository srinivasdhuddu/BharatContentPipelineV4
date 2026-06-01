using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PredictionDriftDetectorTests
{
    [Fact]
    public void Detect_IdenticalDistributionsNoDrift()
    {
        var arr = Enumerable.Range(1, 20).Select(i => (double)i).ToArray();
        var r = PredictionDriftDetector.Detect(arr, arr, threshold: 0.2);
        Assert.False(r.Drifted);
        Assert.Equal(0, r.KsStatistic, 6);
    }

    [Fact]
    public void Detect_LargeShiftDriftsHigh()
    {
        var refArr = Enumerable.Range(1, 20).Select(i => (double)i).ToArray();
        var curArr = Enumerable.Range(101, 20).Select(i => (double)i).ToArray();
        var r = PredictionDriftDetector.Detect(refArr, curArr, threshold: 0.2);
        Assert.True(r.Drifted);
        Assert.True(r.KsStatistic >= 0.5);
    }

    [Fact]
    public void Detect_KsBetweenZeroAndOne()
    {
        var r = PredictionDriftDetector.Detect(new double[] { 1, 2 }, new double[] { 5, 6, 7 });
        Assert.InRange(r.KsStatistic, 0.0, 1.0);
    }

    [Fact]
    public void Detect_MeanShiftIsCurMinusRef()
    {
        var r = PredictionDriftDetector.Detect(new double[] { 1, 2, 3 }, new double[] { 4, 5, 6 });
        Assert.Equal(3, r.MeanShift, 6);
    }

    [Fact]
    public void Detect_CountsAreSet()
    {
        var r = PredictionDriftDetector.Detect(new double[] { 1, 2, 3 }, new double[] { 1, 2 });
        Assert.Equal(3, r.ReferenceCount);
        Assert.Equal(2, r.CurrentCount);
    }

    [Fact]
    public void Detect_BelowThresholdNotDrifted()
    {
        var refArr = Enumerable.Range(1, 100).Select(i => (double)i).ToArray();
        var curArr = Enumerable.Range(2, 100).Select(i => (double)i).ToArray();
        var r = PredictionDriftDetector.Detect(refArr, curArr, threshold: 0.5);
        Assert.False(r.Drifted);
    }

    [Fact]
    public void Detect_ReasonContainsNamespace()
    {
        var r = PredictionDriftDetector.Detect(new double[] { 1, 2 }, new double[] { 1, 2 });
        Assert.Contains("VL.cog.drift", r.Reason);
    }

    [Fact]
    public void Detect_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            PredictionDriftDetector.Detect(Array.Empty<double>(), new double[] { 1 }));
    }

    [Fact]
    public void Detect_RejectsThresholdOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PredictionDriftDetector.Detect(new double[] { 1 }, new double[] { 1 }, threshold: 0));
    }

    [Fact]
    public void Detect_RejectsNonFinite()
    {
        Assert.Throws<ArgumentException>(() =>
            PredictionDriftDetector.Detect(new[] { 1.0, double.NaN }, new[] { 1.0, 2.0 }));
    }
}
