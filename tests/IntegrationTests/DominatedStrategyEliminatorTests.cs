using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DominatedStrategyEliminatorTests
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
    public void Eliminate_PrisonersDilemma_BothToDefect()
    {
        // C dominated by D for both players.
        var row = M(new[,] { { -1.0, -3.0 }, { 0.0, -2.0 } });
        var col = M(new[,] { { -1.0, 0.0 }, { -3.0, -2.0 } });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Single(r.SurvivingRows);
        Assert.Single(r.SurvivingCols);
        Assert.Equal(1, r.SurvivingRows[0]);
        Assert.Equal(1, r.SurvivingCols[0]);
        Assert.Contains("VL.cog.domelim", r.Reason);
    }

    [Fact]
    public void Eliminate_NoDominance_NothingRemoved()
    {
        // Matching pennies has no strict dominance.
        var row = M(new[,] { { 1.0, -1.0 }, { -1.0, 1.0 } });
        var col = M(new[,] { { -1.0, 1.0 }, { 1.0, -1.0 } });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Empty(r.Steps);
        Assert.Equal(2, r.SurvivingRows.Count);
        Assert.Equal(2, r.SurvivingCols.Count);
    }

    [Fact]
    public void Eliminate_RowDominance_ProducesStep()
    {
        // Row 0 strictly dominated by row 1.
        var row = M(new[,] { { 1.0, 1.0 }, { 2.0, 2.0 } });
        var col = M(new[,] { { 0.0, 0.0 }, { 0.0, 0.0 } });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Contains(r.Steps, s => s.Player == "row" && s.Action == 0 && s.DominatedBy == 1);
    }

    [Fact]
    public void Eliminate_ColDominance_ProducesStep()
    {
        // Col 0 strictly dominated by col 1 (col player maximises C).
        var row = M(new[,] { { 0.0, 0.0 }, { 0.0, 0.0 } });
        var col = M(new[,] { { 1.0, 2.0 }, { 1.0, 2.0 } });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Contains(r.Steps, s => s.Player == "col" && s.Action == 0 && s.DominatedBy == 1);
    }

    [Fact]
    public void Eliminate_IteratedToSinglePoint_ResolvesGame()
    {
        // 3x3 game where iterated elimination uniquely solves it.
        // Build so that row 2 dominates row 0; once row 0 is gone, col 2 dominates col 0;
        // then row 1 dominates row 2 amongst the surviving cols, etc.
        var row = M(new[,]
        {
            { 0.0, 0.0, 0.0 },
            { 5.0, 5.0, 5.0 },
            { 1.0, 1.0, 1.0 },
        });
        var col = M(new[,]
        {
            { 0.0, 0.0, 0.0 },
            { 0.0, 0.0, 0.0 },
            { 0.0, 0.0, 0.0 },
        });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Equal(new[] { 1 }, r.SurvivingRows.ToArray());
        Assert.Equal(3, r.SurvivingCols.Count);
    }

    [Fact]
    public void Eliminate_NonStrictDominance_NotEliminated()
    {
        // Equal payoffs - not strict, so no elimination.
        var row = M(new[,] { { 1.0, 1.0 }, { 1.0, 1.0 } });
        var col = M(new[,] { { 1.0, 1.0 }, { 1.0, 1.0 } });
        var r = DominatedStrategyEliminator.Eliminate(row, col);
        Assert.Empty(r.Steps);
    }

    [Fact]
    public void Eliminate_NullRow_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DominatedStrategyEliminator.Eliminate(null!, M(new[,] { { 1.0 } })));
    }

    [Fact]
    public void Eliminate_RowCountMismatch_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DominatedStrategyEliminator.Eliminate(
                M(new[,] { { 1.0 } }),
                M(new[,] { { 1.0 }, { 2.0 } })));
    }

    [Fact]
    public void Eliminate_EmptyRows_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            DominatedStrategyEliminator.Eliminate(
                new List<IReadOnlyList<double>>(),
                new List<IReadOnlyList<double>>()));
    }

    [Fact]
    public void Eliminate_RecordsBlankPlayer_Throws()
    {
        Assert.Throws<ArgumentException>(() => new EliminationStep(" ", 0, 1, "x"));
    }
}
