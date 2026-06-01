using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Iterated elimination of strictly dominated strategies for two-player games.
/// Row i is strictly dominated by row k iff R[k,j] &gt; R[i,j] for all surviving j.
/// Column j is strictly dominated by column m iff C[i,m] &gt; C[i,j] for all surviving i.
/// Iterates until no further eliminations occur. Pure projection.
/// </summary>
public static class DominatedStrategyEliminator
{
    private const string Ns = "VL.cog.domelim";

    public static EliminationReport Eliminate(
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
        for (var i = 0; i < rows; i++)
        {
            if (rowPayoffs[i] is null || colPayoffs[i] is null)
                throw new ArgumentException($"Row {i} null.");
            if (rowPayoffs[i].Count != cols || colPayoffs[i].Count != cols)
                throw new ArgumentException($"Row {i} column count mismatch.");
        }

        var liveRows = new SortedSet<int>(Enumerable.Range(0, rows));
        var liveCols = new SortedSet<int>(Enumerable.Range(0, cols));
        var steps = new List<EliminationStep>();
        var iterations = 0;
        var changed = true;

        while (changed)
        {
            changed = false;
            iterations++;

            // Row eliminations
            var rowVictim = -1;
            var rowDom = -1;
            foreach (var i in liveRows)
            {
                foreach (var k in liveRows)
                {
                    if (i == k) continue;
                    var dominates = true;
                    foreach (var j in liveCols)
                    {
                        if (rowPayoffs[k][j] <= rowPayoffs[i][j]) { dominates = false; break; }
                    }
                    if (dominates) { rowVictim = i; rowDom = k; break; }
                }
                if (rowVictim != -1) break;
            }
            if (rowVictim != -1)
            {
                liveRows.Remove(rowVictim);
                steps.Add(new EliminationStep("row", rowVictim, rowDom,
                    $"row {rowVictim} strictly dominated by row {rowDom}"));
                changed = true;
                continue;
            }

            // Column eliminations
            var colVictim = -1;
            var colDom = -1;
            foreach (var j in liveCols)
            {
                foreach (var m in liveCols)
                {
                    if (j == m) continue;
                    var dominates = true;
                    foreach (var i in liveRows)
                    {
                        if (colPayoffs[i][m] <= colPayoffs[i][j]) { dominates = false; break; }
                    }
                    if (dominates) { colVictim = j; colDom = m; break; }
                }
                if (colVictim != -1) break;
            }
            if (colVictim != -1)
            {
                liveCols.Remove(colVictim);
                steps.Add(new EliminationStep("col", colVictim, colDom,
                    $"col {colVictim} strictly dominated by col {colDom}"));
                changed = true;
            }
        }

        var reason = $"{Ns}: rows={rows} cols={cols} eliminated={steps.Count} " +
                     $"surviving_rows={liveRows.Count} surviving_cols={liveCols.Count} iters={iterations}";
        return new EliminationReport(
            liveRows.ToArray(), liveCols.ToArray(), steps, iterations, reason);
    }
}

public sealed record EliminationStep(string Player, int Action, int DominatedBy, string Reason)
{
    public string Player { get; init; } = !string.IsNullOrWhiteSpace(Player)
        ? Player
        : throw new ArgumentException("Player must be non-blank.", nameof(Player));
}

public sealed record EliminationReport(
    IReadOnlyList<int> SurvivingRows,
    IReadOnlyList<int> SurvivingCols,
    IReadOnlyList<EliminationStep> Steps,
    int Iterations,
    string Reason);
