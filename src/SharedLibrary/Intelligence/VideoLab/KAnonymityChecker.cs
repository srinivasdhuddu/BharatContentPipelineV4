using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KAnonymityReport(
    bool Satisfies,
    int K,
    int SmallestClassSize,
    int ClassCount,
    IReadOnlyList<int> ViolatingClassSizes,
    string Reason);

/// <summary>
/// k-anonymity check: the dataset partitions on the chosen quasi-identifier columns
/// into equivalence classes; the dataset satisfies k-anonymity iff every class has
/// at least k records (Sweeney 2002). Small classes are reported.
/// </summary>
public static class KAnonymityChecker
{
    private const string Ns = "VL.cog.kanon";

    public static KAnonymityReport Check(
        IReadOnlyList<IReadOnlyList<string>> rows,
        IReadOnlyList<int> quasiIdentifierColumns,
        int k)
    {
        if (rows is null) throw new ArgumentNullException(nameof(rows));
        if (quasiIdentifierColumns is null) throw new ArgumentNullException(nameof(quasiIdentifierColumns));
        if (rows.Count == 0) throw new ArgumentException("rows must be non-empty.", nameof(rows));
        if (quasiIdentifierColumns.Count == 0)
            throw new ArgumentException("at least one quasi-identifier column required.", nameof(quasiIdentifierColumns));
        if (k < 1) throw new ArgumentOutOfRangeException(nameof(k), "k must be >= 1.");

        int width = rows[0].Count;
        foreach (var col in quasiIdentifierColumns)
        {
            if (col < 0 || col >= width)
                throw new ArgumentOutOfRangeException(nameof(quasiIdentifierColumns),
                    $"column index {col} out of range [0,{width}).");
        }

        var classes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row is null) throw new ArgumentException("row must not be null.", nameof(rows));
            if (row.Count != width)
                throw new ArgumentException("rows must have uniform width.", nameof(rows));

            var key = string.Join("\u001f", quasiIdentifierColumns.Select(c => row[c] ?? ""));
            classes[key] = classes.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        int smallest = classes.Values.Min();
        var violating = classes.Values.Where(v => v < k).OrderBy(v => v).ToArray();
        bool ok = smallest >= k;

        return new KAnonymityReport(ok, k, smallest, classes.Count, violating,
            $"{Ns}: classes={classes.Count}, min={smallest}, k={k}, ok={ok}.");
    }
}
