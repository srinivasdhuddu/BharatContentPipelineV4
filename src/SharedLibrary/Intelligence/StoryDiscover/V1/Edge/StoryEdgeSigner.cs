// Bharat Cinema OS · E16.D2 — Story edge signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StoryDiscover.V1.Edge;

public static class StoryEdgeSigner
{
    public const string Ns = "cinema.story.discover.edge";

    public static StoryEdge Assemble(string fromNodeId, string toNodeId, string kindTag, long weightMicro)
    {
        ArgumentNullException.ThrowIfNull(fromNodeId);
        ArgumentNullException.ThrowIfNull(toNodeId);
        ArgumentNullException.ThrowIfNull(kindTag);
        if (string.IsNullOrEmpty(fromNodeId)) throw new InvalidOperationException(Reason("from-empty"));
        if (string.IsNullOrEmpty(toNodeId)) throw new InvalidOperationException(Reason("to-empty"));
        if (string.IsNullOrEmpty(kindTag)) throw new InvalidOperationException(Reason("kind-empty"));
        if (string.Equals(fromNodeId, toNodeId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("self-loop"));
        if (weightMicro < 0) throw new InvalidOperationException(Reason("weight-negative"));

        return new StoryEdge(
            Schema: StoryEdge.SchemaTag,
            FromNodeId: fromNodeId,
            ToNodeId: toNodeId,
            KindTag: kindTag,
            WeightMicro: weightMicro,
            EdgeHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(StoryEdge e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var stripped = e with { EdgeHashBlake2b = "", SignatureHex = "" };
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

    public static StoryEdge Sign(StoryEdge e, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        var bytes = CanonicalJson(e);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return e with
        {
            EdgeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(StoryEdge e, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (string.IsNullOrEmpty(e.EdgeHashBlake2b)) return false;
        if (string.IsNullOrEmpty(e.SignatureHex)) return false;
        var bytes = CanonicalJson(e);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), e.EdgeHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + e.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
