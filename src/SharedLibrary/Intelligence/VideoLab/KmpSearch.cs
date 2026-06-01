using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KmpSearchReport(IReadOnlyList<int> Matches, int[] FailureFunction, string Reason);

/// <summary>
/// Knuth-Morris-Pratt exact substring search. The failure function pi[i] is
/// the length of the longest proper prefix of pattern[..i+1] that is also a
/// suffix; building it costs O(m). Searching scans text once with no
/// backtracking: on mismatch, fall back to pi[matched-1]. Total O(n + m).
/// </summary>
public static class KmpSearch
{
    private const string Ns = "VL.cog.kmp";

    public static KmpSearchReport Search(string text, string pattern)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (pattern is null) throw new ArgumentNullException(nameof(pattern));
        if (pattern.Length == 0)
            throw new ArgumentException("pattern must be non-empty.", nameof(pattern));

        int[] pi = BuildFailure(pattern);
        var matches = new List<int>();
        int q = 0;
        for (int i = 0; i < text.Length; i++)
        {
            while (q > 0 && pattern[q] != text[i]) q = pi[q - 1];
            if (pattern[q] == text[i]) q++;
            if (q == pattern.Length)
            {
                matches.Add(i - q + 1);
                q = pi[q - 1];
            }
        }
        return new KmpSearchReport(matches, pi,
            $"{Ns} matches={matches.Count}; n={text.Length}, m={pattern.Length}");
    }

    private static int[] BuildFailure(string p)
    {
        int[] pi = new int[p.Length];
        int k = 0;
        for (int i = 1; i < p.Length; i++)
        {
            while (k > 0 && p[k] != p[i]) k = pi[k - 1];
            if (p[k] == p[i]) k++;
            pi[i] = k;
        }
        return pi;
    }
}
