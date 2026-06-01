// Bharat Cinema OS · N10 sub-step N10.2 · WorldSoulManifest + signer.
//
// SchemaTag "cinema.antaranga.loka.v1". SoulAffinityCsv canonical:
// `soulId:affinityBp;…` ordinal-sorted by soulId, affinityBp 0..10000.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public sealed record WorldSoulManifest(
    string Schema,
    string LokaId,
    string RasaDominantCsv,
    string RasaForbiddenCsv,
    string SoulAffinityCsv,
    int    MaxConcurrentSouls,
    bool   SupportsAntarangaDescent,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.antaranga.loka.v1";
}

public readonly record struct SoulAffinity(string SoulId, int AffinityBp);

public static class WorldSoulManifestSigner
{
    public const string Ns = "cinema.antaranga.loka";

    public static WorldSoulManifest Assemble(
        string                       lokaId,
        string                       rasaDominantCsv,
        string                       rasaForbiddenCsv,
        IReadOnlyList<SoulAffinity>  affinities,
        int                          maxConcurrentSouls,
        bool                         supportsAntarangaDescent)
    {
        if (!LokaCatalogue.IsLoka(lokaId))
            throw new InvalidOperationException(Reason("loka-id-not-in-catalogue"));
        if (string.IsNullOrWhiteSpace(rasaDominantCsv))
            throw new InvalidOperationException(Reason("rasa-dominant-empty"));
        ArgumentNullException.ThrowIfNull(affinities);
        if (maxConcurrentSouls <= 0)
            throw new InvalidOperationException(Reason("max-concurrent-non-positive"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in affinities)
        {
            if (string.IsNullOrEmpty(a.SoulId))
                throw new InvalidOperationException(Reason("affinity-csv-malformed"));
            if (a.AffinityBp < 0 || a.AffinityBp > 10000)
                throw new InvalidOperationException(Reason("affinity-out-of-range"));
            if (!seen.Add(a.SoulId))
                throw new InvalidOperationException(Reason("affinity-soul-duplicate"));
        }
        var canonical = string.Join(";", affinities
            .OrderBy(a => a.SoulId, StringComparer.Ordinal)
            .Select(a => a.SoulId + ":" + a.AffinityBp.ToString(CultureInfo.InvariantCulture)));

        return new WorldSoulManifest(
            Schema:                   WorldSoulManifest.SchemaTag,
            LokaId:                   lokaId,
            RasaDominantCsv:          rasaDominantCsv,
            RasaForbiddenCsv:         rasaForbiddenCsv ?? "",
            SoulAffinityCsv:          canonical,
            MaxConcurrentSouls:       maxConcurrentSouls,
            SupportsAntarangaDescent: supportsAntarangaDescent,
            ManifestHashBlake2b:      "",
            SignatureHex:             "");
    }

    public static bool TryLookupAffinity(string soulAffinityCsv, string soulId, out int affinityBp)
    {
        affinityBp = 0;
        if (string.IsNullOrEmpty(soulAffinityCsv) || string.IsNullOrEmpty(soulId)) return false;
        foreach (var row in soulAffinityCsv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = row.Split(':');
            if (parts.Length != 2) continue;
            if (!string.Equals(parts[0], soulId, StringComparison.Ordinal)) continue;
            if (int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bp))
            {
                affinityBp = bp;
                return true;
            }
        }
        return false;
    }

    private static byte[] CanonicalJson(WorldSoulManifest r)
    {
        var stripped = r with { ManifestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static WorldSoulManifest Sign(WorldSoulManifest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldSoulManifest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))        return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
