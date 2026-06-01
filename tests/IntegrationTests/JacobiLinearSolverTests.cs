using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class JacobiLinearSolverTests
{
    private static IReadOnlyList<IReadOnlyList<double>> M(double[,] m)
    {
        var rows = new List<IReadOnlyList<double>>();
        for (var i = 0; i < m.GetLength(0); i++)
        {
            var r = new double[m.GetLength(1)];
            for (var j = 0; j < m.GetLength(1); j++) r[j] = m[i, j];
            rows.Add(r);
        }
        return rows;
    }

    [Fact]
    public void Solve_DiagonallyDominant_Converges()
    {
        // 10x + 2y = 28, 3x + 8y = 38 -> x=2, y=4.
        var a = M(new[,] { { 10.0, 2.0 }, { 3.0, 8.0 } });
        var b = new[] { 28.0, 38.0 };
        var r = JacobiLinearSolver.Solve(a, b);
        Assert.True(r.Converged);
        Assert.True(r.DiagonallyDominant);
        Assert.Equal(2.0, r.Solution[0], 6);
        Assert.Equal(4.0, r.Solution[1], 6);
    }

    [Fact]
    public void Solve_Identity_ReturnsB()
    {
        var a = M(new[,] { { 1.0, 0.0 }, { 0.0, 1.0 } });
        var b = new[] { 7.0, -3.0 };
        var r = JacobiLinearSolver.Solve(a, b);
        Assert.True(r.Converged);
        Assert.Equal(7.0, r.Solution[0], 9);
        Assert.Equal(-3.0, r.Solution[1], 9);
    }

    [Fact]
    public void Solve_ResidualSmallWhenConverged()
    {
        var a = M(new[,] { { 5.0, 1.0, 0.0 }, { 1.0, 6.0, 2.0 }, { 0.0, 2.0, 7.0 } });
        var b = new[] { 6.0, 9.0, 9.0 };
        var r = JacobiLinearSolver.Solve(a, b);
        Assert.True(r.Converged);
        Assert.True(r.ResidualInf < 1e-6);
    }

    [Fact]
    public void Solve_NotDominant_FlaggedFalse()
    {
        // Diagonal not dominant.
        var a = M(new[,] { { 1.0, 2.0 }, { 3.0, 1.0 } });
        var b = new[] { 1.0, 1.0 };
        var r = JacobiLinearSolver.Solve(a, b, maxIterations: 5);
        Assert.False(r.DiagonallyDominant);
    }

    [Fact]
    public void Solve_ZeroDiagonal_Throws()
    {
        var a = M(new[,] { { 0.0, 1.0 }, { 1.0, 1.0 } });
        var b = new[] { 1.0, 1.0 };
        Assert.Throws<ArgumentException>(() => JacobiLinearSolver.Solve(a, b));
    }

    [Fact]
    public void Solve_DimensionMismatch_Throws()
    {
        var a = M(new[,] { { 1.0, 0.0 }, { 0.0, 1.0 } });
        var b = new[] { 1.0 };
        Assert.Throws<ArgumentException>(() => JacobiLinearSolver.Solve(a, b));
    }

    [Fact]
    public void Solve_RaggedRow_Throws()
    {
        var a = new List<IReadOnlyList<double>>
        {
            new[] { 1.0, 0.0 },
            new[] { 1.0 },
        };
        var b = new[] { 1.0, 1.0 };
        Assert.Throws<ArgumentException>(() => JacobiLinearSolver.Solve(a, b));
    }

    [Fact]
    public void Solve_EmptyMatrix_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            JacobiLinearSolver.Solve(new List<IReadOnlyList<double>>(), Array.Empty<double>()));
    }

    [Fact]
    public void Solve_NullMatrix_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            JacobiLinearSolver.Solve(null!, new[] { 1.0 }));
    }

    [Fact]
    public void Solve_BadTolerance_Throws()
    {
        var a = M(new[,] { { 1.0 } });
        var b = new[] { 1.0 };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            JacobiLinearSolver.Solve(a, b, tolerance: 0));
    }
}
