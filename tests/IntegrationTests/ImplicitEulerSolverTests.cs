using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ImplicitEulerSolverTests
{
    [Fact]
    public void Solve_Decay_StableEvenWithLargeStep()
    {
        // y' = -10 y, y(0) = 1; large step (h = 0.5) - explicit Euler diverges, BE is stable.
        var traj = ImplicitEulerSolver.Solve((t, y) => new[] { -10.0 * y[0] }, new[] { 1.0 }, 0, 2.0, 4);
        // Backward Euler iterates to the root y_{n+1} = y_n / (1 + 10 h).
        // With h=0.5: y after 4 steps = 1 / 6^4 = 1/1296 ~ 7.716e-4
        Assert.Equal(1.0 / Math.Pow(6, 4), traj.States[^1][0], 9);
    }

    [Fact]
    public void Solve_FineGrid_ApproximatesAnalytic()
    {
        // y' = -y, y(0)=1; very fine grid -> close to exp(-1).
        var traj = ImplicitEulerSolver.Solve((t, y) => new[] { -y[0] }, new[] { 1.0 }, 0, 1.0, 5000);
        Assert.Equal(Math.Exp(-1), traj.States[^1][0], 3);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Func<double, double[], double[]> f = (t, y) => new[] { -y[0] };
        Assert.Throws<ArgumentOutOfRangeException>(() => ImplicitEulerSolver.Solve(f, new[] { 1.0 }, 0, 1, 0));
        Assert.Throws<ArgumentException>(() => ImplicitEulerSolver.Solve(f, Array.Empty<double>(), 0, 1, 10));
    }
}
