using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KolmogorovSmirnovTests
{
    [Fact]
    public void Run_IdenticalSamples_DZero()
    {
        var s = new[] { 1.0, 2.0, 3.0, 4.0 };
        var r = KolmogorovSmirnov.Run(s, s);
        Assert.Equal(0.0, r.Statistic, 9);
        Assert.Equal(1.0, r.PValueAsymptotic, 6);
    }

    [Fact]
    public void Run_DisjointSamples_DOne()
    {
        var a = new[] { 0.0, 0.1, 0.2 };
        var b = new[] { 5.0, 6.0, 7.0 };
        var r = KolmogorovSmirnov.Run(a, b);
        Assert.Equal(1.0, r.Statistic, 9);
        Assert.True(r.PValueAsymptotic < 0.5);
    }

    [Fact]
    public void Run_KnownDStatistic()
    {
        // a = [1,2,3,4], b = [2,4,6,8].
        // F1 jumps at 1,2,3,4 by 0.25; F2 jumps at 2,4,6,8 by 0.25.
        // After 1: (.25, 0) D=.25. After 2: both 0.50 -> .25 max so far.
        // Between 2 and 3: F1 still .50, F2 .25 -> diff .25. After 3: F1=.75, F2=.25 -> .50.
        // After 4: F1=1, F2=.50 -> .50. After 6: F1=1, F2=.75 -> .25. After 8: 1,1.
        // D = 0.5.
        var a = new[] { 1.0, 2.0, 3.0, 4.0 };
        var b = new[] { 2.0, 4.0, 6.0, 8.0 };
        var r = KolmogorovSmirnov.Run(a, b);
        Assert.Equal(0.5, r.Statistic, 6);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => KolmogorovSmirnov.Run(Array.Empty<double>(), new[] { 1.0 }));
        Assert.Throws<ArgumentException>(() => KolmogorovSmirnov.Run(new[] { 1.0 }, Array.Empty<double>()));
    }
}
