// Bharat Cinema OS · E16.D3 — Story graph signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Graph;

public static class StoryGraphSigner
{
    public const string Ns = "cinema.story.discover.graph";

    public static StoryGraph Assemble(
        ImmutableArray<StoryNode> nodes,
        ImmutableArray<StoryEdge> edges,
        BigInteger eExp, BigInteger n)
    {
        if (nodes.IsDefault) throw new InvalidOperationException(Reason("nodes-default"));
        if (nodes.Length == 0) throw new InvalidOperationException(Reason("nodes-empty"));
        if (edges.IsDefault) throw new InvalidOperationException(Reason("edges-default"));

        var idSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            if (!StoryNodeSigner.Verify(node, eExp, n))
                throw new InvalidOperationException(Reason("node-unsigned"));
            if (!idSet.Add(node.NodeId))
                throw new InvalidOperationException(Reason("node-id-duplicate"));
        }

        foreach (var edge in edges)
        {
            if (!StoryEdgeSigner.Verify(edge, eExp, n))
                throw new InvalidOperationException(Reason("edge-unsigned"));
            if (!idSet.Contains(edge.FromNodeId) || !idSet.Contains(edge.ToNodeId))
                throw new InvalidOperationException(Reason("edge-references-missing-node"));
        }

        return new StoryGraph(
            Schema: StoryGraph.SchemaTag,
            Nodes: nodes,
            Edges: edges,
            GraphHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(StoryGraph g)
    {
        ArgumentNullException.ThrowIfNull(g);
        var stripped = g with { GraphHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static StoryGraph Sign(StoryGraph g, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(g);
        var bytes = CanonicalJson(g);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return g with
        {
            GraphHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(StoryGraph g, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(g);
        if (string.IsNullOrEmpty(g.GraphHashBlake2b)) return false;
        if (string.IsNullOrEmpty(g.SignatureHex)) return false;
        if (g.Nodes.IsDefault || g.Edges.IsDefault) return false;
        var bytes = CanonicalJson(g);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), g.GraphHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + g.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
