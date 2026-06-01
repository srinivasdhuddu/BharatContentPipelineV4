using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConfidenceIntervalProjectorTests
{
    [Fact]
    public void Project_MeanIsArithmetic()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 });
        Assert.Equal(3.0, r.Mean, 6);
    }

    [Fact]
    public void Project_StdDevIsSampleStd()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 });
        // sample std with n-1: sqrt(sum((x-3)^2)/(n-1)) = sqrt(10/4) = sqrt(2.5)
        Assert.Equal(Math.Sqrt(2.5), r.StdDev, 6);
    }

    [Fact]
    public void Project_StdErrorIsStdOverSqrtN()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 });
        Assert.Equal(r.StdDev / Math.Sqrt(5), r.StdError, 6);
    }

    [Fact]
    public void Project_HalfWidthIsTimesStdError()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 });
        Assert.Equal(r.TCritical * r.StdError, r.HalfWidth, 6);
    }

    [Fact]
    public void Project_LowerAndUpperBracketMean()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 });
        Assert.True(r.Lower < r.Mean);
        Assert.True(r.Upper > r.Mean);
        Assert.Equal(r.Mean - r.HalfWidth, r.Lower, 6);
        Assert.Equal(r.Mean + r.HalfWidth, r.Upper, 6);
    }

    [Fact]
    public void Project_HigherConfidenceWidens()
    {
        var r95 = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 }, 0.95);
        var r99 = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 }, 0.99);
        Assert.True(r99.HalfWidth > r95.HalfWidth);
    }

    [Fact]
    public void Project_ConfidenceIsRecorded()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3, 4, 5 }, 0.9);
        Assert.Equal(0.9, r.Confidence, 6);
    }

    [Fact]
    public void Project_ReasonContainsNamespace()
    {
        var r = ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3 });
        Assert.Contains("VL.cog.ci", r.Reason);
    }

    [Fact]
    public void Project_RejectsFewerThanTwo()
    {
        Assert.Throws<ArgumentException>(() =>
            ConfidenceIntervalProjector.Project(new double[] { 1 }));
    }

    [Fact]
    public void Project_RejectsConfidenceOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ConfidenceIntervalProjector.Project(new double[] { 1, 2, 3 }, 1.0));
    }
}
