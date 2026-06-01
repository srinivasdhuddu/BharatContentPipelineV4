// Bharat Cinema OS · E16.D1 — Story node signer.
//
// Story-graph node binding a world entity (E14) to an act-beat
// tag with a mood marker. Identity-locked content-hash so the
// graph layer can refuse tampered subgraphs.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Node;

public static class StoryNodeSigner
{
    public const string Ns = "cinema.story.discover.node";

    public static StoryNode Assemble(string nodeId, string entityRef, string actTag, long moodMicro)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        ArgumentNullException.ThrowIfNull(entityRef);
        ArgumentNullException.ThrowIfNull(actTag);
        if (string.IsNullOrEmpty(nodeId)) throw new InvalidOperationException(Reason("node-id-empty"));
        if (string.IsNullOrEmpty(entityRef)) throw new InvalidOperationException(Reason("entity-ref-empty"));
        if (string.IsNullOrEmpty(actTag)) throw new InvalidOperationException(Reason("act-tag-empty"));

        return new StoryNode(
            Schema: StoryNode.SchemaTag,
            NodeId: nodeId,
            EntityRef: entityRef,
            ActTag: actTag,
            MoodMicro: moodMicro,
            NodeHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(StoryNode n)
    {
        ArgumentNullException.ThrowIfNull(n);
        var stripped = n with { NodeHashBlake2b = "", SignatureHex = "" };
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

    public static StoryNode Sign(StoryNode n, BigInteger d, BigInteger e, BigInteger nMod)
    {
        ArgumentNullException.ThrowIfNull(n);
        var bytes = CanonicalJson(n);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % nMod;
        var sig = RsaModularSign.Sign(msg, d, nMod);
        return n with
        {
            NodeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(StoryNode n, BigInteger eExp, BigInteger nMod)
    {
        ArgumentNullException.ThrowIfNull(n);
        if (string.IsNullOrEmpty(n.NodeHashBlake2b)) return false;
        if (string.IsNullOrEmpty(n.SignatureHex)) return false;
        var bytes = CanonicalJson(n);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), n.NodeHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % nMod;
        if (!BigInteger.TryParse("0" + n.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, nMod) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
