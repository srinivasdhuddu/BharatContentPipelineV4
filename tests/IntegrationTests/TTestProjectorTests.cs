using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class TTestProjectorTests
{
    [Fact]
    public void Run_IdenticalSamples_PValueOne()
    {
        var s = new[] { 1.0, 2.0, 3.0, 4.0, 5.0 };
        var r = TTestProjector.Run(s, s);
        Assert.Equal(0.0, r.TStatistic, 9);
        Assert.Equal(1.0, r.PValueTwoSided, 6);
    }

    [Fact]
    public void Run_LargeMeanGap_RejectsNull()
    {
        var a = new[] { 1.0, 2.0, 3.0, 2.5, 1.5 };
        var b = new[] { 10.0, 11.0, 12.0, 9.5, 10.5 };
        var r = TTestProjector.Run(a, b);
        Assert.True(r.TStatistic < 0);
        Assert.True(r.PValueTwoSided < 0.001, $"p={r.PValueTwoSided}");
    }

    [Fact]
    public void Run_KnownStatistic_MatchesFormula()
    {
        // Hand-computed: a=[1,2,3] mean=2 var=1; b=[2,3,4] mean=3 var=1.
        // t = (2-3)/sqrt(1/3+1/3) = -1/sqrt(2/3) ≈ -1.224744871
        var a = new[] { 1.0, 2.0, 3.0 };
        var b = new[] { 2.0, 3.0, 4.0 };
        var r = TTestProjector.Run(a, b);
        Assert.Equal(-1.224744871391589, r.TStatistic, 6);
        Assert.Equal(4.0, r.DegreesOfFreedom, 6);
        Assert.Equal(2.0, r.Mean1, 9);
        Assert.Equal(3.0, r.Mean2, 9);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => TTestProjector.Run(new[] { 1.0 }, new[] { 1.0, 2.0 }));
        Assert.Throws<ArgumentException>(() => TTestProjector.Run(new[] { 1.0, 2.0 }, new[] { 1.0 }));
    }
}
