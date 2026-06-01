using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DormandPrince54AdaptiveTests
{
    [Fact]
    public void Solve_Exponential_HighAccuracy()
    {
        var traj = DormandPrince54Adaptive.Solve(
            (t, y) => new[] { -y[0] }, new[] { 1.0 }, 0, 5.0,
            absTol: 1e-10, relTol: 1e-10);
        Assert.Equal(Math.Exp(-5), traj.States[^1][0], 8);
        Assert.True(traj.Accepted > 0);
    }

    [Fact]
    public void Solve_Harmonic_OneFullPeriod_ReturnsToInitial()
    {
        var traj = DormandPrince54Adaptive.Solve(
            (t, y) => new[] { y[1], -y[0] }, new[] { 1.0, 0.0 }, 0, 2 * Math.PI,
            absTol: 1e-10, relTol: 1e-10);
        var last = traj.States[^1];
        Assert.Equal(1.0, last[0], 7);
        Assert.Equal(0.0, last[1], 7);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Func<double, double[], double[]> f = (t, y) => new[] { -y[0] };
        Assert.Throws<ArgumentNullException>(() => DormandPrince54Adaptive.Solve(null!, new[] { 1.0 }, 0, 1));
        Assert.Throws<ArgumentException>(() => DormandPrince54Adaptive.Solve(f, Array.Empty<double>(), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DormandPrince54Adaptive.Solve(f, new[] { 1.0 }, 0, 1, absTol: 0));
        Assert.Throws<ArgumentException>(() => DormandPrince54Adaptive.Solve(f, new[] { 1.0 }, 1, 1));
    }
}
