using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AhoCorasickMatch(int PatternIndex, int Position);

public sealed record AhoCorasickReport(IReadOnlyList<AhoCorasickMatch> Matches, int Nodes, string Reason);

/// <summary>
/// Aho-Corasick multi-pattern string matcher. Builds a trie of patterns,
/// then by BFS computes failure links (longest proper suffix that is also a
/// prefix of some pattern) and dictionary (output) links. Search runs in
/// O(n + Σ|p_i| + matches) over the text.
/// </summary>
public static class AhoCorasickAutomaton
{
    private const string Ns = "VL.cog.aho";

    public static AhoCorasickReport SearchAll(string text, IReadOnlyList<string> patterns)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        if (patterns is null) throw new ArgumentNullException(nameof(patterns));
        if (patterns.Count == 0)
            throw new ArgumentException("patterns must be non-empty.", nameof(patterns));
        for (int k = 0; k < patterns.Count; k++)
            if (string.IsNullOrEmpty(patterns[k]))
                throw new ArgumentException($"patterns[{k}] must be non-empty.", nameof(patterns));

        var goTo = new List<Dictionary<char, int>> { new() };
        var fail = new List<int> { 0 };
        var output = new List<List<int>> { new() };

        // Build trie.
        for (int k = 0; k < patterns.Count; k++)
        {
            int cur = 0;
            foreach (var c in patterns[k])
            {
                if (!goTo[cur].TryGetValue(c, out int nxt))
                {
                    nxt = goTo.Count;
                    goTo.Add(new Dictionary<char, int>());
                    fail.Add(0);
                    output.Add(new List<int>());
                    goTo[cur][c] = nxt;
                }
                cur = nxt;
            }
            output[cur].Add(k);
        }

        // BFS to build failure links and merge outputs from dictionary links.
        var q = new Queue<int>();
        foreach (var kv in goTo[0]) q.Enqueue(kv.Value);
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            foreach (var kv in goTo[u])
            {
                char c = kv.Key; int v = kv.Value;
                int f = fail[u];
                while (f != 0 && !goTo[f].ContainsKey(c)) f = fail[f];
                fail[v] = goTo[f].TryGetValue(c, out int t) && t != v ? t : 0;
                output[v].AddRange(output[fail[v]]);
                q.Enqueue(v);
            }
        }

        // Search.
        var matches = new List<AhoCorasickMatch>();
        int state = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            while (state != 0 && !goTo[state].ContainsKey(c)) state = fail[state];
            if (goTo[state].TryGetValue(c, out int nxt)) state = nxt;
            foreach (var pIdx in output[state])
                matches.Add(new AhoCorasickMatch(pIdx, i - patterns[pIdx].Length + 1));
        }
        return new AhoCorasickReport(matches, goTo.Count,
            $"{Ns} nodes={goTo.Count}, matches={matches.Count}");
    }
}
