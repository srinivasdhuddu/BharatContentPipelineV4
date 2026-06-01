using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BoyerMooreSearchReport(IReadOnlyList<int> Matches, string Reason);

/// <summary>
/// Boyer-Moore exact substring search with the bad-character heuristic.
/// On mismatch at pattern position j with text char c, shift pattern so that
/// the rightmost occurrence of c in pattern aligns with the text position;
/// if c never occurs, shift by j+1. Sublinear on average (O(n/m) best),
/// O(n*m) worst. We also use the strong-good-suffix-by-fallback (simple)
/// safe shift = max(1, j - badChar[c]) to guarantee progress.
/// </summary>
public static class BoyerMooreSearch
{
    private const string Ns = "VL.cog.bm";
    private const int Alphabet = 256;

    public static BoyerMooreSearchReport Search(string text, string pattern)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (pattern is null) throw new ArgumentNullException(nameof(pattern));
        if (pattern.Length == 0)
            throw new ArgumentException("pattern must be non-empty.", nameof(pattern));

        int n = text.Length, m = pattern.Length;
        int[] last = BuildLastOccurrence(pattern);
        var matches = new List<int>();

        int s = 0;
        while (s <= n - m)
        {
            int j = m - 1;
            while (j >= 0 && pattern[j] == text[s + j]) j--;
            if (j < 0)
            {
                matches.Add(s);
                s += m < 2 ? 1 : m - last[s + m < n ? text[s + m] & 0xFF : 0];
            }
            else
            {
                int c = text[s + j] & 0xFF;
                int shift = j - last[c];
                s += shift > 0 ? shift : 1;
            }
        }
        return new BoyerMooreSearchReport(matches,
            $"{Ns} matches={matches.Count}; n={n}, m={m}");
    }

    private static int[] BuildLastOccurrence(string p)
    {
        int[] last = new int[Alphabet];
        for (int i = 0; i < Alphabet; i++) last[i] = -1;
        for (int i = 0; i < p.Length; i++) last[p[i] & 0xFF] = i;
        return last;
    }
}
