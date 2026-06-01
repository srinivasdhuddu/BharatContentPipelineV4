// Bharat Cinema OS · E19.K2 — Casting query signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cast.V1.Query;

public static class CastingQuerySigner
{
    public const string Ns = "cinema.cast.query";

    public static CastingQuery Assemble(
        string queryId,
        string requiredMorphologyTag,
        string requiredVoiceTag,
        string requiredTemperamentTag)
    {
        if (string.IsNullOrWhiteSpace(queryId)) throw new InvalidOperationException(Reason("query-id-empty"));
        if (string.IsNullOrWhiteSpace(requiredMorphologyTag)) throw new InvalidOperationException(Reason("morphology-tag-empty"));
        if (string.IsNullOrWhiteSpace(requiredVoiceTag)) throw new InvalidOperationException(Reason("voice-tag-empty"));
        if (string.IsNullOrWhiteSpace(requiredTemperamentTag)) throw new InvalidOperationException(Reason("temperament-tag-empty"));
        return new CastingQuery(
            Schema: CastingQuery.SchemaTag,
            QueryId: queryId,
            RequiredMorphologyTag: requiredMorphologyTag,
            RequiredVoiceTag: requiredVoiceTag,
            RequiredTemperamentTag: requiredTemperamentTag,
            QueryHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CastingQuery q)
    {
        ArgumentNullException.ThrowIfNull(q);
        var stripped = q with { QueryHashBlake2b = "", SignatureHex = "" };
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

    public static CastingQuery Sign(CastingQuery q, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(q);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return q with
        {
            QueryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CastingQuery q, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(q);
        if (string.IsNullOrEmpty(q.QueryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(q.SignatureHex)) return false;
        var bytes = CanonicalJson(q);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), q.QueryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + q.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
