using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ConjugateGradientSolverTests
{
    [Fact]
    public void Run_SolvesSpd2x2()
    {
        // A = [[4, 1],[1, 3]] (SPD), b = [1, 2]; exact solution = [1/11, 7/11].
        var A = new double[][] { new[] { 4.0, 1.0 }, new[] { 1.0, 3.0 } };
        var b = new[] { 1.0, 2.0 };
        var r = ConjugateGradientSolver.Run(A, b);
        Assert.True(r.Converged);
        Assert.Equal(1.0 / 11.0, r.Solution[0], 8);
        Assert.Equal(7.0 / 11.0, r.Solution[1], 8);
    }

    [Fact]
    public void Run_ConvergesInAtMostNSteps_Spd3x3()
    {
        var A = new double[][]
        {
            new[] { 2.0, -1.0, 0.0 },
            new[] { -1.0, 2.0, -1.0 },
            new[] { 0.0, -1.0, 2.0 }
        };
        var b = new[] { 1.0, 0.0, 1.0 };
        var r = ConjugateGradientSolver.Run(A, b);
        Assert.True(r.Iterations <= 3);
        Assert.True(r.FinalResidualNorm < 1e-8);
    }

    [Fact]
    public void Run_NonSpd_Throws()
    {
        // Negative-definite matrix triggers p^T A p <= 0 on first step.
        var A = new double[][] { new[] { -1.0, 0.0 }, new[] { 0.0, -2.0 } };
        var b = new[] { 1.0, 1.0 };
        Assert.Throws<InvalidOperationException>(() => ConjugateGradientSolver.Run(A, b));
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentException>(() => ConjugateGradientSolver.Run(Array.Empty<double[]>(), Array.Empty<double>()));
        Assert.Throws<ArgumentException>(() => ConjugateGradientSolver.Run(new[] { new[] { 1.0 } }, new[] { 1.0, 2.0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ConjugateGradientSolver.Run(new[] { new[] { 1.0 } }, new[] { 1.0 }, tolerance: 0));
    }
}
