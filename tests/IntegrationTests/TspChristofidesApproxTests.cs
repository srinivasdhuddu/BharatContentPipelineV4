using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class TspChristofidesApproxTests
{
    [Fact]
    public void Solve_FourCityMetric_VisitsAllAndReturns()
    {
        // 4 cities on a unit square. OPT tour cost = 4 (perimeter).
        double[,] d = new double[,]
        {
            { 0, 1, Math.Sqrt(2), 1 },
            { 1, 0, 1, Math.Sqrt(2) },
            { Math.Sqrt(2), 1, 0, 1 },
            { 1, Math.Sqrt(2), 1, 0 }
        };
        var r = TspChristofidesApprox.Solve(d);
        Assert.Equal(5, r.Tour.Count); // n+1 with return
        Assert.Equal(r.Tour[0], r.Tour[^1]);
        Assert.Equal(4, r.Tour.Take(4).Distinct().Count());
        // 1.5 * OPT = 6; greedy may differ but on this instance it should be reasonable.
        Assert.True(r.Cost <= 6.0 + 1e-9, $"cost {r.Cost} > 6");
    }

    [Fact]
    public void Solve_TwoCity_ReturnsBackAndForth()
    {
        double[,] d = new double[,] { { 0, 5 }, { 5, 0 } };
        var r = TspChristofidesApprox.Solve(d);
        Assert.Equal(new[] { 0, 1, 0 }, r.Tour);
        Assert.Equal(10, r.Cost, 9);
    }

    [Fact]
    public void Solve_LineOf3Cities_Optimal()
    {
        // Cities on a line: 0 at 0, 1 at 1, 2 at 3. Distances metric.
        double[,] d = new double[,]
        {
            { 0, 1, 3 },
            { 1, 0, 2 },
            { 3, 2, 0 }
        };
        var r = TspChristofidesApprox.Solve(d);
        Assert.Equal(4, r.Tour.Count);
        Assert.True(r.Cost >= 6.0 - 1e-9); // OPT = 6 (0->1->2->0 is 1+2+3)
        Assert.True(r.Cost <= 9.0 + 1e-9); // 1.5 * OPT
    }

    [Fact]
    public void Solve_ValidatesSymmetry()
    {
        double[,] d = new double[,] { { 0, 1, 2 }, { 9, 0, 1 }, { 2, 1, 0 } };
        Assert.Throws<ArgumentException>(() => TspChristofidesApprox.Solve(d));
    }

    [Fact]
    public void Solve_ValidatesDiagonalZero()
    {
        double[,] d = new double[,] { { 1, 1 }, { 1, 0 } };
        Assert.Throws<ArgumentException>(() => TspChristofidesApprox.Solve(d));
    }

    [Fact]
    public void Solve_ValidatesNonNegative()
    {
        double[,] d = new double[,] { { 0, -1 }, { -1, 0 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => TspChristofidesApprox.Solve(d));
    }
}
