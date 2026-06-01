using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PureNashFinderTests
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
    public void Find_PrisonersDilemma_OneEquilibrium()
    {
        // Canonical PD: (Defect, Defect) is the only pure NE.
        // Row payoffs:        Col payoffs:
        //   C   D                C   D
        // C  -1  -3             C  -1  0
        // D   0  -2             D  -3  -2
        var row = M(new[,] { { -1.0, -3.0 }, { 0.0, -2.0 } });
        var col = M(new[,] { { -1.0, 0.0 }, { -3.0, -2.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(1, r.EquilibriumCount);
        Assert.Equal(1, r.Equilibria[0].RowAction);
        Assert.Equal(1, r.Equilibria[0].ColAction);
        Assert.Contains("VL.cog.nash", r.Reason);
    }

    [Fact]
    public void Find_StagHunt_TwoPureEquilibria()
    {
        // (Stag, Stag) and (Hare, Hare).
        var row = M(new[,] { { 4.0, 0.0 }, { 3.0, 3.0 } });
        var col = M(new[,] { { 4.0, 3.0 }, { 0.0, 3.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(2, r.EquilibriumCount);
    }

    [Fact]
    public void Find_MatchingPennies_NoPureEquilibrium()
    {
        var row = M(new[,] { { 1.0, -1.0 }, { -1.0, 1.0 } });
        var col = M(new[,] { { -1.0, 1.0 }, { 1.0, -1.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(0, r.EquilibriumCount);
    }

    [Fact]
    public void Find_BattleOfSexes_TwoEquilibria()
    {
        var row = M(new[,] { { 2.0, 0.0 }, { 0.0, 1.0 } });
        var col = M(new[,] { { 1.0, 0.0 }, { 0.0, 2.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(2, r.EquilibriumCount);
    }

    [Fact]
    public void Find_DegenerateAllZero_AllCellsAreEquilibria()
    {
        var row = M(new[,] { { 0.0, 0.0 }, { 0.0, 0.0 } });
        var col = M(new[,] { { 0.0, 0.0 }, { 0.0, 0.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(4, r.EquilibriumCount);
    }

    [Fact]
    public void Find_Asymmetric_CorrectShape()
    {
        var row = M(new[,] { { 1.0, 2.0, 3.0 }, { 0.0, 0.0, 0.0 } });
        var col = M(new[,] { { 1.0, 1.0, 1.0 }, { 0.0, 0.0, 0.0 } });
        var r = PureNashFinder.Find(row, col);
        Assert.Equal(2, r.Rows);
        Assert.Equal(3, r.Cols);
    }

    [Fact]
    public void Find_NullRow_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PureNashFinder.Find(null!, M(new[,] { { 1.0 } })));
    }

    [Fact]
    public void Find_NullCol_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PureNashFinder.Find(M(new[,] { { 1.0 } }), null!));
    }

    [Fact]
    public void Find_EmptyRows_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            PureNashFinder.Find(new List<IReadOnlyList<double>>(), new List<IReadOnlyList<double>>()));
    }

    [Fact]
    public void Find_RowCountMismatch_Throws()
    {
        var a = M(new[,] { { 1.0 } });
        var b = M(new[,] { { 1.0 }, { 2.0 } });
        Assert.Throws<ArgumentException>(() => PureNashFinder.Find(a, b));
    }
}
