using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RungeKutta4Tests
{
    [Fact]
    public void Solve_Exponential_MatchesAnalytic()
    {
        // y' = -y, y(0) = 1; analytic y(t) = exp(-t).
        var traj = RungeKutta4.Solve((t, y) => new[] { -y[0] }, new[] { 1.0 }, 0, 2.0, 200);
        double last = traj.States[^1][0];
        Assert.Equal(Math.Exp(-2), last, 7);
    }

    [Fact]
    public void Solve_Harmonic_PreservesAmplitude_To4thOrder()
    {
        // y'' = -y, as y0' = y1, y1' = -y0; amplitude sqrt(y0^2+y1^2) should ~1.
        var traj = RungeKutta4.Solve((t, y) => new[] { y[1], -y[0] }, new[] { 1.0, 0.0 }, 0, 2 * Math.PI, 1000);
        var last = traj.States[^1];
        double amp = Math.Sqrt(last[0] * last[0] + last[1] * last[1]);
        Assert.Equal(1.0, amp, 6);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Func<double, double[], double[]> f = (t, y) => new[] { -y[0] };
        Assert.Throws<ArgumentNullException>(() => RungeKutta4.Solve(null!, new[] { 1.0 }, 0, 1, 10));
        Assert.Throws<ArgumentNullException>(() => RungeKutta4.Solve(f, null!, 0, 1, 10));
        Assert.Throws<ArgumentException>(() => RungeKutta4.Solve(f, Array.Empty<double>(), 0, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => RungeKutta4.Solve(f, new[] { 1.0 }, 0, 1, 0));
        Assert.Throws<ArgumentException>(() => RungeKutta4.Solve(f, new[] { 1.0 }, 1, 1, 10));
    }
}
