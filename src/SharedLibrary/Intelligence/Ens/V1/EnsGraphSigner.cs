// Bharat Cinema OS · E34 — ENS signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ens.V1;

public static class EnsGraphSigner
{
    public const string Ns = "cinema.ens.graph";

    public static EnsGraphReceipt Assemble(
        string graphId,
        string storyAxisTag,
        string nativityAxisTag,
        ImmutableArray<EnsBeat> beats,
        ImmutableArray<EnsEdge> edges)
    {
        if (string.IsNullOrWhiteSpace(graphId)) throw new InvalidOperationException(Reason("graph-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (beats.IsDefault) throw new InvalidOperationException(Reason("beats-default"));
        if (beats.Length == 0) throw new InvalidOperationException(Reason("beats-empty"));
        if (edges.IsDefault) throw new InvalidOperationException(Reason("edges-default"));

        var seenBeats = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in beats)
        {
            if (string.IsNullOrWhiteSpace(b.BeatId)) throw new InvalidOperationException(Reason("beat-id-empty"));
            if (string.IsNullOrWhiteSpace(b.BeatKind)) throw new InvalidOperationException(Reason("beat-kind-empty"));
            if (string.IsNullOrWhiteSpace(b.StoryAxisTag)) throw new InvalidOperationException(Reason("beat-story-axis-empty"));
            if (string.IsNullOrWhiteSpace(b.NativityAxisTag)) throw new InvalidOperationException(Reason("beat-nativity-axis-empty"));
            if (string.IsNullOrWhiteSpace(b.PayloadHashBlake2b)) throw new InvalidOperationException(Reason("beat-payload-empty"));
            if (!seenBeats.Add(b.BeatId)) throw new InvalidOperationException(Reason("beat-id-duplicate"));
        }

        foreach (var e in edges)
        {
            if (string.IsNullOrWhiteSpace(e.FromBeatId)) throw new InvalidOperationException(Reason("edge-from-empty"));
            if (string.IsNullOrWhiteSpace(e.ToBeatId)) throw new InvalidOperationException(Reason("edge-to-empty"));
            if (string.IsNullOrWhiteSpace(e.RelationKind)) throw new InvalidOperationException(Reason("edge-relation-empty"));
            if (!seenBeats.Contains(e.FromBeatId)) throw new InvalidOperationException(Reason("edge-from-unknown-beat"));
            if (!seenBeats.Contains(e.ToBeatId)) throw new InvalidOperationException(Reason("edge-to-unknown-beat"));
            if (string.Equals(e.FromBeatId, e.ToBeatId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("edge-self-loop"));
        }

        var beatsMerkle = ComputeBeatsMerkle(beats);
        var edgesMerkle = ComputeEdgesMerkle(edges);

        return new EnsGraphReceipt(
            Schema: EnsGraphReceipt.SchemaTag,
            GraphId: graphId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            BeatCount: beats.Length,
            EdgeCount: edges.Length,
            BeatsMerkleHashBlake2b: beatsMerkle,
            EdgesMerkleHashBlake2b: edgesMerkle,
            GraphHashBlake2b: "",
            SignatureHex: "");
    }

    public static string ComputeBeatsMerkle(ImmutableArray<EnsBeat> beats)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < beats.Length; i++)
        {
            if (i > 0) sb.Append('|');
            var b = beats[i];
            sb.Append(b.BeatId).Append(':').Append(b.BeatKind).Append(':')
              .Append(b.StoryAxisTag).Append(':').Append(b.NativityAxisTag).Append(':')
              .Append(b.PayloadHashBlake2b);
        }
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    public static string ComputeEdgesMerkle(ImmutableArray<EnsEdge> edges)
    {
        if (edges.Length == 0)
            return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes("cinema.ens.edges.empty"), 32).Digest);
        var sb = new StringBuilder();
        for (var i = 0; i < edges.Length; i++)
        {
            if (i > 0) sb.Append('|');
            var e = edges[i];
            sb.Append(e.FromBeatId).Append("->").Append(e.ToBeatId).Append(':').Append(e.RelationKind);
        }
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(EnsGraphReceipt r)
    {
        var stripped = r with { GraphHashBlake2b = "", SignatureHex = "" };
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

    public static EnsGraphReceipt Sign(EnsGraphReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            GraphHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EnsGraphReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.GraphHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.GraphHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
