using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class AdamsBashforth4Tests
{
    [Fact]
    public void Solve_Exponential_MatchesAnalytic()
    {
        var traj = AdamsBashforth4.Solve((t, y) => new[] { -y[0] }, new[] { 1.0 }, 0, 2.0, 400);
        double last = traj.States[^1][0];
        Assert.Equal(Math.Exp(-2), last, 6);
    }

    [Fact]
    public void Solve_Linear_Constant_Derivative()
    {
        // y' = 1, y(0) = 0; y(t) = t.
        var traj = AdamsBashforth4.Solve((t, y) => new[] { 1.0 }, new[] { 0.0 }, 0, 5.0, 50);
        Assert.Equal(5.0, traj.States[^1][0], 9);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Func<double, double[], double[]> f = (t, y) => new[] { -y[0] };
        Assert.Throws<ArgumentOutOfRangeException>(() => AdamsBashforth4.Solve(f, new[] { 1.0 }, 0, 1, 3));
        Assert.Throws<ArgumentNullException>(() => AdamsBashforth4.Solve(null!, new[] { 1.0 }, 0, 1, 10));
    }
}
