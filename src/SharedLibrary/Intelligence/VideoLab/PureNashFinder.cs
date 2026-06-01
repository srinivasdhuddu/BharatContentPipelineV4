using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Pure-strategy Nash equilibrium finder for two-player bimatrix games.
/// A cell (i,j) is a Nash equilibrium when row i is a best response to column j
/// (R[i,j] = max_k R[k,j]) AND column j is a best response to row i
/// (C[i,j] = max_k C[i,k]). Pure projection - no I/O, no clock, no DI.
/// </summary>
public static class PureNashFinder
{
    private const string Ns = "VL.cog.nash";

    public static NashReport Find(
        IReadOnlyList<IReadOnlyList<double>> rowPayoffs,
        IReadOnlyList<IReadOnlyList<double>> colPayoffs)
    {
        ArgumentNullException.ThrowIfNull(rowPayoffs);
        ArgumentNullException.ThrowIfNull(colPayoffs);
        if (rowPayoffs.Count == 0)
            throw new ArgumentException("rowPayoffs must be non-empty.", nameof(rowPayoffs));
        if (rowPayoffs.Count != colPayoffs.Count)
            throw new ArgumentException("Row count mismatch.", nameof(colPayoffs));

        var rows = rowPayoffs.Count;
        var cols = rowPayoffs[0].Count;
        if (cols == 0)
            throw new ArgumentException("Columns must be non-empty.", nameof(rowPayoffs));

        for (var i = 0; i < rows; i++)
        {
            if (rowPayoffs[i] is null || colPayoffs[i] is null)
                throw new ArgumentException($"Row {i} is null.");
            if (rowPayoffs[i].Count != cols || colPayoffs[i].Count != cols)
                throw new ArgumentException($"Row {i} has inconsistent column count.");
        }

        // For each column j, find max row payoff (row's best responses).
        var colMaxRow = new double[cols];
        for (var j = 0; j < cols; j++)
        {
            var m = double.NegativeInfinity;
            for (var i = 0; i < rows; i++) if (rowPayoffs[i][j] > m) m = rowPayoffs[i][j];
            colMaxRow[j] = m;
        }

        // For each row i, find max col payoff (col's best responses).
        var rowMaxCol = new double[rows];
        for (var i = 0; i < rows; i++)
        {
            var m = double.NegativeInfinity;
            for (var j = 0; j < cols; j++) if (colPayoffs[i][j] > m) m = colPayoffs[i][j];
            rowMaxCol[i] = m;
        }

        var eqs = new List<NashEquilibrium>();
        for (var i = 0; i < rows; i++)
        {
            for (var j = 0; j < cols; j++)
            {
                if (rowPayoffs[i][j] == colMaxRow[j] && colPayoffs[i][j] == rowMaxCol[i])
                {
                    eqs.Add(new NashEquilibrium(i, j, rowPayoffs[i][j], colPayoffs[i][j]));
                }
            }
        }

        var reason = $"{Ns}: rows={rows} cols={cols} pure_eq_count={eqs.Count}";
        return new NashReport(rows, cols, eqs, eqs.Count, reason);
    }
}

public sealed record NashEquilibrium(int RowAction, int ColAction, double RowPayoff, double ColPayoff)
{
    public int RowAction { get; init; } = RowAction >= 0
        ? RowAction
        : throw new ArgumentOutOfRangeException(nameof(RowAction));

    public int ColAction { get; init; } = ColAction >= 0
        ? ColAction
        : throw new ArgumentOutOfRangeException(nameof(ColAction));
}

public sealed record NashReport(
    int Rows,
    int Cols,
    IReadOnlyList<NashEquilibrium> Equilibria,
    int EquilibriumCount,
    string Reason);
