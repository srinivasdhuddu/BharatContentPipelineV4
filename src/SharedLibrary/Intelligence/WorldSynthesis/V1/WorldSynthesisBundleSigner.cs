// RCOS-L8 — WorldSynthesisBundle signer.
//
// PascalCase canonical JSON (mirrors E27 / MultiverseSelection),
// Blake2b-256, textbook RSA charter triple. Verify refuses unaccepted
// look-dev bundles, schema mismatch, or tampered fields.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.WorldSynthesis.V1;

public static class WorldSynthesisBundleSigner
{
    public const string Ns = "cinema.rcos.world";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(WorldSynthesisBundle r)
    {
        var stripped = r with { WorldHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static WorldSynthesisBundle Sign(WorldSynthesisBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        if (!string.Equals(r.Schema, WorldSynthesisBundle.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("schema-mismatch"));
        if (!r.LookDevAccepted)
            throw new InvalidOperationException(Reason("lookdev-not-accepted"));
        if (r.LookDev.LookDevAggregateThousandths < LookDevPreview.AcceptanceFloorThousandths)
            throw new InvalidOperationException(Reason($"lookdev-below-floor:{r.LookDev.LookDevAggregateThousandths}"));
        if (r.ScatterRules.IsDefault || r.ScatterRules.Length == 0)
            throw new InvalidOperationException(Reason("scatter-rules-empty"));
        if (r.NodeGraph.IsDefault || r.NodeGraph.Length == 0)
            throw new InvalidOperationException(Reason("node-graph-empty"));
        if (string.IsNullOrWhiteSpace(r.GeometryNodesScriptHashBlake2b))
            throw new InvalidOperationException(Reason("script-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            WorldHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldSynthesisBundle r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (!string.Equals(r.Schema, WorldSynthesisBundle.SchemaTag, StringComparison.Ordinal)) return false;
        if (!r.LookDevAccepted) return false;
        if (r.LookDev is null) return false;
        if (r.LookDev.LookDevAggregateThousandths < LookDevPreview.AcceptanceFloorThousandths) return false;
        if (r.ScatterRules.IsDefault || r.ScatterRules.Length == 0) return false;
        if (r.NodeGraph.IsDefault || r.NodeGraph.Length == 0) return false;
        if (string.IsNullOrEmpty(r.WorldHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.WorldHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
