using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChangePointDetectorTests
{
    private static ChangePointSample[] StepSeries()
    {
        // mean ~5 for first half, ~15 for second half
        var arr = new ChangePointSample[10];
        for (int i = 0; i < 5; i++) arr[i] = new ChangePointSample(i, 5);
        for (int i = 5; i < 10; i++) arr[i] = new ChangePointSample(i, 15);
        return arr;
    }

    [Fact]
    public void Detect_FindsChangeNearMid()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 5);
        // CUSUM grows most negative just before the step then climbs back.
        Assert.True(r.Detected);
        Assert.InRange(r.ChangePointIndex, 3, 5);
    }

    [Fact]
    public void Detect_CusumLengthEqualsN()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 5);
        Assert.Equal(10, r.Cusum.Count);
    }

    [Fact]
    public void Detect_CusumEndsNearZero()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 5);
        Assert.Equal(0, r.Cusum[^1], 6);
    }

    [Fact]
    public void Detect_FlatSeriesNotDetected()
    {
        var arr = Enumerable.Range(0, 6)
            .Select(i => new ChangePointSample(i, 7)).ToArray();
        var r = ChangePointDetector.Detect(arr, threshold: 1);
        Assert.False(r.Detected);
        Assert.Equal(0, r.MaxAbsCusum, 6);
    }

    [Fact]
    public void Detect_MeanIsArithmeticMean()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 5);
        Assert.Equal(10.0, r.Mean, 6);
    }

    [Fact]
    public void Detect_BelowThresholdIsNotDetected()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 1000);
        Assert.False(r.Detected);
    }

    [Fact]
    public void Detect_ReasonContainsNamespace()
    {
        var r = ChangePointDetector.Detect(StepSeries(), threshold: 5);
        Assert.Contains("VL.cog.changepoint", r.Reason);
    }

    [Fact]
    public void Detect_RejectsFewerThanTwo()
    {
        Assert.Throws<ArgumentException>(() =>
            ChangePointDetector.Detect(new[] { new ChangePointSample(0, 1) }, threshold: 1));
    }

    [Fact]
    public void Detect_RejectsNonPositiveThreshold()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChangePointDetector.Detect(StepSeries(), threshold: 0));
    }

    [Fact]
    public void Sample_RejectsNegativeT()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChangePointSample(-1, 1));
    }
}
