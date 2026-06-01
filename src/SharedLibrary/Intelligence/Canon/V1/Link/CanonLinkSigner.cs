// Bharat Cinema OS · E17.C2 — Canon link signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Canon.V1.Link;

public static class CanonLinkSigner
{
    public const string Ns = "cinema.canon.link";

    public static CanonLink Assemble(string fromEntryId, string toEntryId, string relationTag, long affinityMicro)
    {
        if (string.IsNullOrWhiteSpace(fromEntryId)) throw new InvalidOperationException(Reason("from-empty"));
        if (string.IsNullOrWhiteSpace(toEntryId)) throw new InvalidOperationException(Reason("to-empty"));
        if (string.IsNullOrWhiteSpace(relationTag)) throw new InvalidOperationException(Reason("relation-empty"));
        if (string.Equals(fromEntryId, toEntryId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("self-link"));
        if (affinityMicro < 0) throw new InvalidOperationException(Reason("affinity-negative"));
        return new CanonLink(
            Schema: CanonLink.SchemaTag,
            FromEntryId: fromEntryId,
            ToEntryId: toEntryId,
            RelationTag: relationTag,
            AffinityMicro: affinityMicro,
            LinkHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CanonLink l)
    {
        ArgumentNullException.ThrowIfNull(l);
        var stripped = l with { LinkHashBlake2b = "", SignatureHex = "" };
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

    public static CanonLink Sign(CanonLink l, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(l);
        var bytes = CanonicalJson(l);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return l with
        {
            LinkHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CanonLink l, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(l);
        if (string.IsNullOrEmpty(l.LinkHashBlake2b)) return false;
        if (string.IsNullOrEmpty(l.SignatureHex)) return false;
        var bytes = CanonicalJson(l);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), l.LinkHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + l.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
