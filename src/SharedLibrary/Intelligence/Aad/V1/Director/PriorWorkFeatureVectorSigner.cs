// Bharat Cinema OS · N5 sub-step N5.2 · PriorWorkFeatureVectorSigner.
//
// NES pattern. Ns "cinema.aad.prior". Charter triple D=2753, E=17,
// N=3233 for fixtures.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public static class PriorWorkFeatureVectorSigner
{
    public const string Ns = "cinema.aad.prior";

    public static PriorWorkFeatureVector Assemble(int filmCount, string aggregatedFeatureCsv)
    {
        if (filmCount < 0)
            throw new InvalidOperationException(Reason("film-count-negative"));
        if (string.IsNullOrWhiteSpace(aggregatedFeatureCsv))
            throw new InvalidOperationException(Reason("aggregated-feature-csv-empty"));
        return new PriorWorkFeatureVector(
            Schema:                  PriorWorkFeatureVector.SchemaTag,
            FilmCount:               filmCount,
            AggregatedFeatureCsv:    aggregatedFeatureCsv,
            PriorFeatureHashBlake2b: "",
            SignatureHex:            "");
    }

    private static byte[] CanonicalJson(PriorWorkFeatureVector r)
    {
        var stripped = r with { PriorFeatureHashBlake2b = "", SignatureHex = "" };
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

    public static PriorWorkFeatureVector Sign(PriorWorkFeatureVector r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PriorFeatureHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex            = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PriorWorkFeatureVector r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.PriorFeatureHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))            return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PriorFeatureHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
