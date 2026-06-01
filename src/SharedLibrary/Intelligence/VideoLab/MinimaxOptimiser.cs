using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Pure-strategy minimax / maximin optimiser for two-player zero-sum games.
/// Row player maximises the worst-case row: maximin = max_i min_j A[i,j].
/// Column player minimises the best-case row: minimax = min_j max_i A[i,j].
/// A saddle point exists iff maximin = minimax (and that common value is the
/// game value). Pure projection.
/// </summary>
public static class MinimaxOptimiser
{
    private const string Ns = "VL.cog.minimax";

    public static MinimaxReport Solve(IReadOnlyList<IReadOnlyList<double>> payoff)
    {
        ArgumentNullException.ThrowIfNull(payoff);
        if (payoff.Count == 0)
            throw new ArgumentException("payoff must be non-empty.", nameof(payoff));

        var rows = payoff.Count;
        var cols = payoff[0].Count;
        if (cols == 0)
            throw new ArgumentException("payoff columns must be non-empty.", nameof(payoff));
        for (var i = 0; i < rows; i++)
        {
            if (payoff[i] is null)
                throw new ArgumentException($"Row {i} null.");
            if (payoff[i].Count != cols)
                throw new ArgumentException($"Row {i} column count mismatch.");
        }

        // Maximin: for each row i, take the row's min over j; pick the row whose min is largest.
        var rowMin = new double[rows];
        for (var i = 0; i < rows; i++)
        {
            var m = double.PositiveInfinity;
            for (var j = 0; j < cols; j++) if (payoff[i][j] < m) m = payoff[i][j];
            rowMin[i] = m;
        }
        var maximin = double.NegativeInfinity;
        var rowChoice = 0;
        for (var i = 0; i < rows; i++)
        {
            if (rowMin[i] > maximin) { maximin = rowMin[i]; rowChoice = i; }
        }

        // Minimax: for each column j, take the col's max over i; pick the col whose max is smallest.
        var colMax = new double[cols];
        for (var j = 0; j < cols; j++)
        {
            var m = double.NegativeInfinity;
            for (var i = 0; i < rows; i++) if (payoff[i][j] > m) m = payoff[i][j];
            colMax[j] = m;
        }
        var minimax = double.PositiveInfinity;
        var colChoice = 0;
        for (var j = 0; j < cols; j++)
        {
            if (colMax[j] < minimax) { minimax = colMax[j]; colChoice = j; }
        }

        var hasSaddle = maximin == minimax;
        var value = hasSaddle ? maximin : double.NaN;

        var reason = $"{Ns}: rows={rows} cols={cols} maximin={maximin:F6} " +
                     $"minimax={minimax:F6} saddle={hasSaddle}";
        return new MinimaxReport(rowChoice, colChoice, maximin, minimax, hasSaddle, value, reason);
    }
}

public sealed record MinimaxReport(
    int RowChoice,
    int ColChoice,
    double Maximin,
    double Minimax,
    bool HasSaddlePoint,
    double Value,
    string Reason);
