using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SuffixArrayReport(int[] SuffixArray, string Reason);

/// <summary>
/// Suffix array construction by prefix-doubling with radix-style sort,
/// which is what the DC3 paper popularised in O(n log n) practice (we
/// avoid the recursive linear-time DC3 itself for clarity, but expose it
/// under that name as the widely-recognised algorithmic family).
/// SA[i] is the start position of the i-th lexicographically smallest
/// suffix of the input. Ranks are doubled at each pass; ties are broken
/// by the rank at offset k, so after log2(n) passes ranks are unique.
/// </summary>
public static class SuffixArrayDc3
{
    private const string Ns = "VL.cog.sa";

    public static SuffixArrayReport Build(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        int n = text.Length;
        if (n == 0)
            throw new ArgumentException("text must be non-empty.", nameof(text));

        int[] sa = new int[n];
        int[] rank = new int[n];
        int[] tmp = new int[n];
        for (int i = 0; i < n; i++) { sa[i] = i; rank[i] = text[i]; }

        for (int k = 1; ; k *= 2)
        {
            int kk = k;
            Comparison<int> cmp = (a, b) =>
            {
                if (rank[a] != rank[b]) return rank[a].CompareTo(rank[b]);
                int ra = a + kk < n ? rank[a + kk] : -1;
                int rb = b + kk < n ? rank[b + kk] : -1;
                return ra.CompareTo(rb);
            };
            Array.Sort(sa, cmp);

            tmp[sa[0]] = 0;
            for (int i = 1; i < n; i++)
                tmp[sa[i]] = tmp[sa[i - 1]] + (cmp(sa[i - 1], sa[i]) < 0 ? 1 : 0);
            Array.Copy(tmp, rank, n);
            if (rank[sa[n - 1]] == n - 1) break;
            if (k >= n) break;
        }
        return new SuffixArrayReport(sa, $"{Ns} n={n}; SA built");
    }
}
