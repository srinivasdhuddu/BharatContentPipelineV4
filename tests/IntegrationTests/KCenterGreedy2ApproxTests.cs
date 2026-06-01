using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class KCenterGreedy2ApproxTests
{
    [Fact]
    public void Solve_4Points_Square_PicksOpposites()
    {
        // 4 corners of unit square: (0,0),(1,0),(0,1),(1,1)
        double[] X = { 0, 1, 0, 1 };
        double[] Y = { 0, 0, 1, 1 };
        var d = new double[4, 4];
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                d[i, j] = Math.Sqrt((X[i] - X[j]) * (X[i] - X[j]) + (Y[i] - Y[j]) * (Y[i] - Y[j]));
        var r = KCenterGreedy2Approx.Solve(d, 2);
        Assert.Equal(2, r.Centers.Count);
        // Optimal radius is sqrt(2)/2 ≈ 0.707; 2-approx <= sqrt(2) ≈ 1.414.
        Assert.True(r.Radius <= Math.Sqrt(2) + 1e-9);
        Assert.True(r.Radius > 0);
    }

    [Fact]
    public void Solve_KEqualsN_ZeroRadius()
    {
        var d = new double[3, 3] { { 0, 1, 2 }, { 1, 0, 1 }, { 2, 1, 0 } };
        var r = KCenterGreedy2Approx.Solve(d, 3);
        Assert.Equal(0.0, r.Radius);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        var d = new double[2, 2];
        Assert.Throws<ArgumentNullException>(() => KCenterGreedy2Approx.Solve(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => KCenterGreedy2Approx.Solve(d, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => KCenterGreedy2Approx.Solve(d, 3));
        Assert.Throws<ArgumentException>(() => KCenterGreedy2Approx.Solve(new double[2, 3], 1));
    }
}
