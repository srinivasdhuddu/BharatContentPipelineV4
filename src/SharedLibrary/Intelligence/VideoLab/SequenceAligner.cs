using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SequenceAlignmentReport(
    int LengthA,
    int LengthB,
    int Score,
    int Matches,
    int Mismatches,
    int GapsA,
    int GapsB,
    string AlignedA,
    string AlignedB,
    string Reason);

public static class SequenceAligner
{
    private const string Ns = "VL.cog.align";

    public static SequenceAlignmentReport Align(
        string a,
        string b,
        int matchScore = 1,
        int mismatchPenalty = -1,
        int gapPenalty = -1)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (matchScore <= 0)
            throw new ArgumentOutOfRangeException(nameof(matchScore), "Match score must be positive.");
        if (mismatchPenalty >= 0)
            throw new ArgumentOutOfRangeException(nameof(mismatchPenalty), "Mismatch penalty must be negative.");
        if (gapPenalty >= 0)
            throw new ArgumentOutOfRangeException(nameof(gapPenalty), "Gap penalty must be negative.");

        int m = a.Length, n = b.Length;
        var dp = new int[m + 1, n + 1];
        for (int i = 0; i <= m; i++) dp[i, 0] = i * gapPenalty;
        for (int j = 0; j <= n; j++) dp[0, j] = j * gapPenalty;
        for (int i = 1; i <= m; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                int diag = dp[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? matchScore : mismatchPenalty);
                int up = dp[i - 1, j] + gapPenalty;
                int left = dp[i, j - 1] + gapPenalty;
                dp[i, j] = Math.Max(diag, Math.Max(up, left));
            }
        }

        var sbA = new StringBuilder();
        var sbB = new StringBuilder();
        int ii = m, jj = n;
        int matches = 0, mismatches = 0, gapsA = 0, gapsB = 0;
        while (ii > 0 || jj > 0)
        {
            if (ii > 0 && jj > 0)
            {
                int score = a[ii - 1] == b[jj - 1] ? matchScore : mismatchPenalty;
                if (dp[ii, jj] == dp[ii - 1, jj - 1] + score)
                {
                    sbA.Append(a[ii - 1]);
                    sbB.Append(b[jj - 1]);
                    if (a[ii - 1] == b[jj - 1]) matches++;
                    else mismatches++;
                    ii--; jj--;
                    continue;
                }
            }
            if (ii > 0 && (jj == 0 || dp[ii, jj] == dp[ii - 1, jj] + gapPenalty))
            {
                sbA.Append(a[ii - 1]);
                sbB.Append('-');
                gapsB++;
                ii--;
            }
            else
            {
                sbA.Append('-');
                sbB.Append(b[jj - 1]);
                gapsA++;
                jj--;
            }
        }
        var alignedA = new string(sbA.ToString().Reverse().ToArray());
        var alignedB = new string(sbB.ToString().Reverse().ToArray());

        int score2 = dp[m, n];
        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} m={1} n={2} score={3} match={4} mismatch={5} gapsA={6} gapsB={7}",
            Ns, m, n, score2, matches, mismatches, gapsA, gapsB);

        return new SequenceAlignmentReport(
            m, n, score2, matches, mismatches, gapsA, gapsB, alignedA, alignedB, reason);
    }
}
