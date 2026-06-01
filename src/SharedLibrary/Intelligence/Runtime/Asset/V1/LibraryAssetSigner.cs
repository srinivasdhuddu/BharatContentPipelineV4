// Phase A5 — LibraryAsset signer.
// Canonical JSON (PascalCase, sorted-by-property-decl, strict numbers,
// enum-as-string) -> Blake2b-256 -> textbook RSA (charter triple).
// Ns: cinema.rcos.runtime.asset

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public static class LibraryAssetSigner
{
    public const string Ns = "cinema.rcos.runtime.asset";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(LibraryAsset a)
    {
        var stripped = a with { AssetHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static LibraryAsset Sign(LibraryAsset a, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (!string.Equals(a.Schema, LibraryAsset.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(R("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(a.AssetId))               throw new InvalidOperationException(R("asset-id-empty"));
        if (string.IsNullOrWhiteSpace(a.Name))                  throw new InvalidOperationException(R("name-empty"));
        if (string.IsNullOrWhiteSpace(a.Format))                throw new InvalidOperationException(R("format-empty"));
        if (a.ContentByteLength <= 0)                           throw new InvalidOperationException(R("content-length-non-positive"));
        if (string.IsNullOrWhiteSpace(a.ContentBytesHashBlake2b)) throw new InvalidOperationException(R("content-hash-empty"));
        if (string.IsNullOrWhiteSpace(a.LicenseTag))            throw new InvalidOperationException(R("license-tag-empty"));
        if (string.IsNullOrWhiteSpace(a.SourceUri))             throw new InvalidOperationException(R("source-uri-empty"));
        if (string.IsNullOrWhiteSpace(a.ProducedAtUtcIso))      throw new InvalidOperationException(R("utc-empty"));
        if (string.IsNullOrWhiteSpace(a.SeedHashBlake2b))       throw new InvalidOperationException(R("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return a with
        {
            AssetHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LibraryAsset a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (!string.Equals(a.Schema, LibraryAsset.SchemaTag, StringComparison.Ordinal)) return false;
        if (string.IsNullOrEmpty(a.AssetHashBlake2b) || string.IsNullOrEmpty(a.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.AssetHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
