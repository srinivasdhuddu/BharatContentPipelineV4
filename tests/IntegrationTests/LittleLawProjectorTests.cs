using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LittleLawProjectorTests
{
    [Fact]
    public void Project_ConsistentSystem_FlagTrue()
    {
        // lambda=10/s, W=2s -> L=20
        var r = LittleLawProjector.Project(10, 2, 20);
        Assert.Equal(20.0, r.PredictedConcurrency, 6);
        Assert.True(r.Consistent);
        Assert.Equal(0.0, r.RelativeError, 6);
        Assert.Contains("VL.cog.little", r.Reason);
    }

    [Fact]
    public void Project_WithinTolerance_Consistent()
    {
        var r = LittleLawProjector.Project(10, 2, 21, tolerance: 0.06);
        Assert.True(r.Consistent);
    }

    [Fact]
    public void Project_OutsideTolerance_Inconsistent()
    {
        var r = LittleLawProjector.Project(10, 2, 30, tolerance: 0.05);
        Assert.False(r.Consistent);
        Assert.True(r.RelativeError > 0.05);
    }

    [Fact]
    public void Project_AbsoluteErrorIsAbsoluteValue()
    {
        var r = LittleLawProjector.Project(10, 2, 18);
        Assert.Equal(2.0, r.AbsoluteError, 6);
    }

    [Fact]
    public void Project_ZeroPredicted_NonZeroObserved_Inconsistent()
    {
        var r = LittleLawProjector.Project(0, 5, 3);
        Assert.False(r.Consistent);
        Assert.True(r.RelativeError > 0);
    }

    [Fact]
    public void Project_ZeroPredictedZeroObserved_Consistent()
    {
        var r = LittleLawProjector.Project(0, 0, 0);
        Assert.True(r.Consistent);
    }

    [Fact]
    public void Project_NegativeArrivalRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LittleLawProjector.Project(-1, 1, 1));
    }

    [Fact]
    public void Project_NegativeMeanResidence_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LittleLawProjector.Project(1, -1, 1));
    }

    [Fact]
    public void Project_NegativeObservedConcurrency_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LittleLawProjector.Project(1, 1, -1));
    }

    [Fact]
    public void Project_ToleranceOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LittleLawProjector.Project(1, 1, 1, tolerance: 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => LittleLawProjector.Project(1, 1, 1, tolerance: -0.1));
    }
}
