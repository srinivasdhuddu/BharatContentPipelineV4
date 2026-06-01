using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChiSquaredIndependenceTests
{
    [Fact]
    public void Run_PerfectIndependence_StatisticZero()
    {
        // Rows proportional to each other -> O = E -> chi2 = 0.
        var t = new int[][]
        {
            new[] { 10, 20 },
            new[] { 5, 10 }
        };
        var r = ChiSquaredIndependence.Run(t);
        Assert.Equal(0.0, r.Statistic, 9);
        Assert.Equal(1, r.DegreesOfFreedom);
        Assert.Equal(1.0, r.PValue, 6);
    }

    [Fact]
    public void Run_StrongDependence_RejectsNull()
    {
        var t = new int[][]
        {
            new[] { 90, 10 },
            new[] { 10, 90 }
        };
        var r = ChiSquaredIndependence.Run(t);
        Assert.True(r.Statistic > 100);
        Assert.True(r.PValue < 1e-10, $"p={r.PValue}");
    }

    [Fact]
    public void Run_KnownStatistic2x2()
    {
        // Standard textbook 2x2: O=[[12,8],[6,14]], total 40.
        // Row sums {20,20}, col sums {18,22}.
        // E = [[9,11],[9,11]]; chi2 = (3^2/9 + 3^2/11)*2 = 2*(1+0.81818...) ≈ 3.6363636
        var t = new int[][] { new[] { 12, 8 }, new[] { 6, 14 } };
        var r = ChiSquaredIndependence.Run(t);
        Assert.Equal(3.636363636363636, r.Statistic, 6);
        Assert.Equal(1, r.DegreesOfFreedom);
        // p ≈ 0.0566
        Assert.True(r.PValue > 0.05 && r.PValue < 0.07, $"p={r.PValue}");
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => ChiSquaredIndependence.Run(new int[][] { new[] { 1, 2 } }));
        Assert.Throws<ArgumentException>(() => ChiSquaredIndependence.Run(new int[][] { new[] { 1 }, new[] { 2 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChiSquaredIndependence.Run(new int[][] { new[] { -1, 0 }, new[] { 0, 1 } }));
        Assert.Throws<ArgumentException>(() => ChiSquaredIndependence.Run(new int[][] { new[] { 0, 0 }, new[] { 0, 0 } }));
    }
}
