// Bharat Cinema OS - Phase PCDU-1 - PcduSigner.
//
// Pure-static kernel that mints a signed PcduNode from a
// kind+parents+canonical-payload triple, and verifies a node's
// NodeId + signature on read.
//
// Mint pipeline:
//   (1) Validate Kind in enum.
//   (2) Validate every ParentId is hex (Blake2b-256 = 64 chars).
//   (3) Sort ParentIds Ordinal-ascending.
//   (4) Validate PayloadCanonical non-empty + UTF-8 valid JSON
//       (parses + serialises identically).
//   (5) Compute NodeId = Blake2b-256 over canonical-JSON of
//       node-with-NodeId-and-SignatureHex blanked.
//   (6) Sign textbook RSA: msg = NodeIdInt mod n; sig = msg^d mod n.
//
// Verify mirrors the mint: re-compute NodeId, re-compute
// msg^(eExp) mod n == msg-from-NodeId.
//
// Charter fixture triple: D=2753, E=17, N=3233. Production
// triple is injected at deploy time.
//
// Reason-trace Ns = "rcos.pcdu.node".

namespace SharedLibrary.Intelligence.Pcdu.V1;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

public sealed class PcduMintFailedException : Exception
{
    public string Stage { get; }
    public PcduMintFailedException(string stage, string reason) : base(reason)
    {
        Stage = stage;
    }
}

public static class PcduSigner
{
    public const string Ns = "rcos.pcdu.node";

    public const string StageKind = "kind";
    public const string StageParentId = "parent-id";
    public const string StagePayload = "payload";

    private const int Blake2bHexLen = 64;

    public static PcduNode Mint(
        PcduKind kind,
        IReadOnlyList<string> parentIds,
        string payloadCanonical,
        string reasonTail,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (!Enum.IsDefined(typeof(PcduKind), kind))
            throw new PcduMintFailedException(
                StageKind,
                ReasonOf($"kind-undefined|value={(int)kind}"));

        ArgumentNullException.ThrowIfNull(parentIds);
        foreach (var pid in parentIds)
        {
            if (string.IsNullOrWhiteSpace(pid))
                throw new PcduMintFailedException(
                    StageParentId,
                    ReasonOf("parent-id-empty"));
            if (pid.Length != Blake2bHexLen || !IsHex(pid))
                throw new PcduMintFailedException(
                    StageParentId,
                    ReasonOf($"parent-id-not-blake2b-hex|value={pid}"));
        }

        if (string.IsNullOrWhiteSpace(payloadCanonical))
            throw new PcduMintFailedException(
                StagePayload,
                ReasonOf("payload-empty"));

        // Validate payload is JSON by round-tripping through
        // JsonDocument. We do not enforce canonicality byte-for-
        // byte here; producing engines are responsible (charter
        // discipline). A non-canonical payload will simply
        // produce a different NodeId from the same logical
        // value, surfacing as a Replay failure.
        try
        {
            using var _ = JsonDocument.Parse(payloadCanonical);
        }
        catch (JsonException jx)
        {
            throw new PcduMintFailedException(
                StagePayload,
                ReasonOf($"payload-not-json|{jx.Message}"));
        }

        var sortedParents = parentIds
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToImmutableArray();

        var draft = new PcduNode(
            Schema: PcduNode.SchemaTag,
            Kind: kind,
            ParentIds: sortedParents,
            PayloadCanonical: payloadCanonical,
            Reason: ReasonOf(string.IsNullOrEmpty(reasonTail) ? "minted" : $"minted|{reasonTail}"),
            NodeId: "",
            SignatureHex: "");

        var nodeIdBytes = CanonicalHash(draft);
        var nodeIdHex = Convert.ToHexString(nodeIdBytes);
        var msg = new BigInteger(nodeIdBytes, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);

        return draft with
        {
            NodeId = nodeIdHex,
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PcduNode node, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (string.IsNullOrEmpty(node.NodeId)) return false;
        if (string.IsNullOrEmpty(node.SignatureHex)) return false;
        if (node.NodeId.Length != Blake2bHexLen) return false;
        if (!IsHex(node.NodeId)) return false;
        if (!Enum.IsDefined(typeof(PcduKind), node.Kind)) return false;

        // Re-canonicalise: ParentIds must already be ordinally
        // sorted; if not, tamper.
        for (int i = 1; i < node.ParentIds.Length; i++)
        {
            if (string.CompareOrdinal(node.ParentIds[i - 1], node.ParentIds[i]) > 0)
                return false;
        }

        var nodeIdBytes = CanonicalHash(node);
        var nodeIdHex = Convert.ToHexString(nodeIdBytes);
        if (!string.Equals(nodeIdHex, node.NodeId, StringComparison.OrdinalIgnoreCase))
            return false;

        var expected = new BigInteger(nodeIdBytes, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + node.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalHash(PcduNode node)
    {
        var stripped = node with { NodeId = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return Blake2bHash.Hash(ms.ToArray(), 32).Digest;
    }

    private static bool IsHex(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok) return false;
        }
        return true;
    }

    private static string ReasonOf(string tail) => $"{Ns}|{tail}";
}
