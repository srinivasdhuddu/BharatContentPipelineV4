using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HuffmanCodeReport(
    IReadOnlyDictionary<char, string> Codes,
    double AverageCodeLength,
    double Entropy,
    int TotalSymbols,
    string Reason);

/// <summary>
/// Huffman coding: builds a prefix-free code by repeatedly merging the two
/// lowest-frequency nodes. Result satisfies Kraft equality and average length
/// L satisfies H(X) &lt;= L &lt; H(X) + 1 (Shannon source-coding bound).
/// Tie-breaks are deterministic (smaller frequency, then smaller leaf char).
/// </summary>
public static class HuffmanCodeBuilder
{
    private const string Ns = "VL.cog.huffman";

    private sealed record Node(int Freq, char? Leaf, Node? Left, Node? Right, char SmallestLeaf);

    public static HuffmanCodeReport Build(IReadOnlyDictionary<char, int> frequencies)
    {
        if (frequencies is null) throw new ArgumentNullException(nameof(frequencies));
        if (frequencies.Count == 0) throw new ArgumentException("frequencies must be non-empty.", nameof(frequencies));
        foreach (var kv in frequencies)
            if (kv.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(frequencies), "every frequency must be > 0.");

        var nodes = frequencies
            .Select(kv => new Node(kv.Value, kv.Key, null, null, kv.Key))
            .OrderBy(n => n.Freq)
            .ThenBy(n => n.SmallestLeaf)
            .ToList();

        if (nodes.Count == 1)
        {
            var only = nodes[0].Leaf!.Value;
            var single = new Dictionary<char, string> { [only] = "0" };
            int total = nodes[0].Freq;
            return new HuffmanCodeReport(single, AverageCodeLength: 1.0, Entropy: 0.0, total,
                $"{Ns}: degenerate single-symbol alphabet.");
        }

        while (nodes.Count > 1)
        {
            var a = nodes[0]; var b = nodes[1];
            nodes.RemoveAt(0); nodes.RemoveAt(0);

            char small = a.SmallestLeaf < b.SmallestLeaf ? a.SmallestLeaf : b.SmallestLeaf;
            var merged = new Node(a.Freq + b.Freq, null, a, b, small);

            // Insert maintaining order.
            int idx = nodes.FindIndex(n =>
                n.Freq > merged.Freq || (n.Freq == merged.Freq && n.SmallestLeaf > merged.SmallestLeaf));
            if (idx < 0) nodes.Add(merged); else nodes.Insert(idx, merged);
        }

        var codes = new Dictionary<char, string>();
        Walk(nodes[0], "", codes);

        int totalFreq = frequencies.Values.Sum();
        double avg = frequencies.Sum(kv => (double)kv.Value * codes[kv.Key].Length) / totalFreq;
        double entropy = 0.0;
        foreach (var kv in frequencies)
        {
            double p = (double)kv.Value / totalFreq;
            entropy -= p * Math.Log2(p);
        }

        return new HuffmanCodeReport(codes, avg, entropy, totalFreq,
            $"{Ns}: |Sigma|={frequencies.Count}, L={avg:R}, H={entropy:R}.");
    }

    private static void Walk(Node node, string prefix, Dictionary<char, string> codes)
    {
        if (node.Leaf is char c) { codes[c] = prefix.Length == 0 ? "0" : prefix; return; }
        Walk(node.Left!, prefix + "0", codes);
        Walk(node.Right!, prefix + "1", codes);
    }
}
