using System;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record EditDistanceReport(
    int SourceLength,
    int TargetLength,
    int Distance,
    int Insertions,
    int Deletions,
    int Substitutions,
    int Matches,
    double NormalizedDistance,
    string Reason);

public static class EditDistanceProjector
{
    private const string Ns = "VL.cog.editdist";

    public static EditDistanceReport Project(string source, string target)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (target is null) throw new ArgumentNullException(nameof(target));

        int m = source.Length;
        int n = target.Length;

        var dp = new int[m + 1, n + 1];
        for (int i = 0; i <= m; i++) dp[i, 0] = i;
        for (int j = 0; j <= n; j++) dp[0, j] = j;

        for (int i = 1; i <= m; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                int cost = source[i - 1] == target[j - 1] ? 0 : 1;
                int del = dp[i - 1, j] + 1;
                int ins = dp[i, j - 1] + 1;
                int sub = dp[i - 1, j - 1] + cost;
                dp[i, j] = Math.Min(Math.Min(del, ins), sub);
            }
        }

        // Backtrack to count operations
        int ii = m, jj = n;
        int insertions = 0, deletions = 0, substitutions = 0, matches = 0;
        while (ii > 0 || jj > 0)
        {
            if (ii > 0 && jj > 0 && source[ii - 1] == target[jj - 1] && dp[ii, jj] == dp[ii - 1, jj - 1])
            {
                matches++;
                ii--; jj--;
            }
            else if (ii > 0 && jj > 0 && dp[ii, jj] == dp[ii - 1, jj - 1] + 1)
            {
                substitutions++;
                ii--; jj--;
            }
            else if (jj > 0 && dp[ii, jj] == dp[ii, jj - 1] + 1)
            {
                insertions++;
                jj--;
            }
            else
            {
                deletions++;
                ii--;
            }
        }

        int distance = dp[m, n];
        int denom = Math.Max(m, n);
        double normalized = denom > 0 ? (double)distance / denom : 0;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} m={1} n={2} d={3} ins={4} del={5} sub={6} match={7} norm={8:F4}",
            Ns, m, n, distance, insertions, deletions, substitutions, matches, normalized);

        return new EditDistanceReport(m, n, distance, insertions, deletions, substitutions, matches, normalized, reason);
    }
}
