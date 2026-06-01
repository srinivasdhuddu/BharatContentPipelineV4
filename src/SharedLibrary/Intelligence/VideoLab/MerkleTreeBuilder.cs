using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record MerkleAuditStep(string SiblingHash, bool SiblingIsRight);

public sealed record MerkleTreeReport(
    int LeafCount,
    int TreeHeight,
    string Root,
    IReadOnlyList<string> LeafHashes,
    string Reason);

public static class MerkleTreeBuilder
{
    private const string Ns = "VL.cog.merkle";

    /// <summary>
    /// Builds a binary Merkle tree over UTF-8 leaf payloads using SHA-256.
    /// Odd levels duplicate the last node (Bitcoin-style) so every level has even count.
    /// </summary>
    public static MerkleTreeReport Build(IReadOnlyList<string> leaves)
    {
        if (leaves is null) throw new ArgumentNullException(nameof(leaves));
        if (leaves.Count == 0)
            throw new ArgumentException("At least 1 leaf required.", nameof(leaves));

        var leafHashes = new List<string>(leaves.Count);
        var level = new List<byte[]>(leaves.Count);
        foreach (var leaf in leaves)
        {
            if (leaf is null) throw new ArgumentException("Leaf payload required.", nameof(leaves));
            var h = Sha256(Encoding.UTF8.GetBytes(leaf));
            level.Add(h);
            leafHashes.Add(ToHex(h));
        }

        var height = 0;
        while (level.Count > 1)
        {
            var next = new List<byte[]>((level.Count + 1) / 2);
            for (var i = 0; i < level.Count; i += 2)
            {
                var l = level[i];
                var r = i + 1 < level.Count ? level[i + 1] : level[i]; // duplicate odd
                next.Add(Sha256(Concat(l, r)));
            }
            level = next;
            height += 1;
        }

        return new MerkleTreeReport(
            leaves.Count,
            height,
            ToHex(level[0]),
            leafHashes,
            $"{Ns}: root={ToHex(level[0])[..Math.Min(12, level[0].Length * 2)]}, height={height}");
    }

    /// <summary>
    /// Verifies a leaf's inclusion in a root by replaying the audit path.
    /// Each step says whether the supplied sibling sits on the right.
    /// </summary>
    public static bool Verify(string leaf, IReadOnlyList<MerkleAuditStep> path, string expectedRoot)
    {
        if (leaf is null) throw new ArgumentNullException(nameof(leaf));
        if (path is null) throw new ArgumentNullException(nameof(path));
        if (string.IsNullOrWhiteSpace(expectedRoot))
            throw new ArgumentException("expectedRoot required.", nameof(expectedRoot));

        var cur = Sha256(Encoding.UTF8.GetBytes(leaf));
        foreach (var step in path)
        {
            var sib = FromHex(step.SiblingHash);
            cur = step.SiblingIsRight ? Sha256(Concat(cur, sib)) : Sha256(Concat(sib, cur));
        }
        return string.Equals(ToHex(cur), expectedRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] Sha256(byte[] data) => SHA256.HashData(data);

    private static byte[] Concat(byte[] a, byte[] b)
    {
        var r = new byte[a.Length + b.Length];
        Buffer.BlockCopy(a, 0, r, 0, a.Length);
        Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
        return r;
    }

    private static string ToHex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    private static byte[] FromHex(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            throw new ArgumentException("hex required.", nameof(s));
        return Convert.FromHexString(s);
    }
}
