using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MinimaxOptimiserTests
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
    public void Solve_SaddlePointGame_HasSaddle()
    {
        // Classic textbook saddle: A[1,1] = 4 is min of its row and max of its col.
        var a = M(new[,]
        {
            { 3.0, 2.0, 5.0 },
            { 6.0, 4.0, 7.0 },
            { 5.0, 3.0, 4.0 },
        });
        var r = MinimaxOptimiser.Solve(a);
        Assert.True(r.HasSaddlePoint);
        Assert.Equal(4.0, r.Value, 9);
        Assert.Equal(4.0, r.Maximin, 9);
        Assert.Equal(4.0, r.Minimax, 9);
        Assert.Contains("VL.cog.minimax", r.Reason);
    }

    [Fact]
    public void Solve_MatchingPennies_NoSaddle()
    {
        var a = M(new[,] { { 1.0, -1.0 }, { -1.0, 1.0 } });
        var r = MinimaxOptimiser.Solve(a);
        Assert.False(r.HasSaddlePoint);
        Assert.True(double.IsNaN(r.Value));
    }

    [Fact]
    public void Solve_AllZero_SaddleAtZero()
    {
        var a = M(new[,] { { 0.0, 0.0 }, { 0.0, 0.0 } });
        var r = MinimaxOptimiser.Solve(a);
        Assert.True(r.HasSaddlePoint);
        Assert.Equal(0.0, r.Value, 9);
    }

    [Fact]
    public void Solve_SingleCell_Trivial()
    {
        var a = M(new[,] { { 7.0 } });
        var r = MinimaxOptimiser.Solve(a);
        Assert.True(r.HasSaddlePoint);
        Assert.Equal(7.0, r.Value, 9);
        Assert.Equal(0, r.RowChoice);
        Assert.Equal(0, r.ColChoice);
    }

    [Fact]
    public void Solve_MaximinNeverExceedsMinimax()
    {
        var a = M(new[,]
        {
            { 1.0, 4.0 },
            { 2.0, 3.0 },
        });
        var r = MinimaxOptimiser.Solve(a);
        Assert.True(r.Maximin <= r.Minimax);
    }

    [Fact]
    public void Solve_DominatedRowDoesNotMislead()
    {
        // Row 0 is dominated; maximin must come from row 1.
        var a = M(new[,]
        {
            { 0.0, 0.0 },
            { 5.0, 5.0 },
        });
        var r = MinimaxOptimiser.Solve(a);
        Assert.Equal(1, r.RowChoice);
        Assert.Equal(5.0, r.Maximin, 9);
    }

    [Fact]
    public void Solve_NullPayoff_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => MinimaxOptimiser.Solve(null!));
    }

    [Fact]
    public void Solve_EmptyPayoff_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MinimaxOptimiser.Solve(new List<IReadOnlyList<double>>()));
    }

    [Fact]
    public void Solve_EmptyColumns_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MinimaxOptimiser.Solve(new List<IReadOnlyList<double>> { Array.Empty<double>() }));
    }

    [Fact]
    public void Solve_RaggedRows_Throws()
    {
        var rows = new List<IReadOnlyList<double>>
        {
            new[] { 1.0, 2.0 },
            new[] { 1.0 },
        };
        Assert.Throws<ArgumentException>(() => MinimaxOptimiser.Solve(rows));
    }
}
