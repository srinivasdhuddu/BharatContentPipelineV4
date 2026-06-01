// Phase A5 — AssetLibraryManifest signer.
// Canonical JSON -> Blake2b -> textbook RSA. Validates Merkle root.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public static class AssetLibraryManifestSigner
{
    public const string Ns = "cinema.rcos.runtime.asset.manifest";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(AssetLibraryManifest m)
    {
        var stripped = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static string ComputeMerkleRoot(System.Collections.Immutable.ImmutableArray<LibraryAsset> assets)
    {
        if (assets.IsDefaultOrEmpty) throw new InvalidOperationException(R("assets-empty"));
        // Stable Merkle: concat each asset's AssetHashBlake2b in declared
        // order, hash the joined UTF-8 bytes. Order is part of the bind.
        var sb = new StringBuilder();
        foreach (var a in assets)
        {
            if (string.IsNullOrWhiteSpace(a.AssetHashBlake2b))
                throw new InvalidOperationException(R($"unsigned-asset:{a.AssetId}"));
            sb.Append(a.AssetHashBlake2b).Append('|');
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    public static AssetLibraryManifest Sign(AssetLibraryManifest m, BigInteger d, BigInteger eExp, BigInteger n,
        BigInteger assetVerifyExp, BigInteger assetVerifyN)
    {
        if (m is null) throw new ArgumentNullException(nameof(m));
        if (!string.Equals(m.Schema, AssetLibraryManifest.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(R("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(m.LibraryId)) throw new InvalidOperationException(R("library-id-empty"));
        if (string.IsNullOrWhiteSpace(m.Version))   throw new InvalidOperationException(R("version-empty"));
        if (m.Assets.IsDefaultOrEmpty)              throw new InvalidOperationException(R("assets-empty"));
        if (m.AssetCount != m.Assets.Length)
            throw new InvalidOperationException(R($"asset-count-mismatch:{m.AssetCount}!={m.Assets.Length}"));
        // Refuse to sign a manifest containing an unsigned/tampered asset.
        foreach (var a in m.Assets)
        {
            if (!LibraryAssetSigner.Verify(a, assetVerifyExp, assetVerifyN))
                throw new InvalidOperationException(R($"asset-not-verified:{a.AssetId}"));
        }
        var computedRoot = ComputeMerkleRoot(m.Assets);
        if (!string.Equals(computedRoot, m.AssetsMerkleRootBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(R($"merkle-mismatch:{m.AssetsMerkleRootBlake2b}!={computedRoot}"));
        if (string.IsNullOrWhiteSpace(m.ProducedAtUtcIso)) throw new InvalidOperationException(R("utc-empty"));
        if (string.IsNullOrWhiteSpace(m.SeedHashBlake2b))  throw new InvalidOperationException(R("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(m), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return m with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AssetLibraryManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (!string.Equals(m.Schema, AssetLibraryManifest.SchemaTag, StringComparison.Ordinal)) return false;
        if (m.Assets.IsDefaultOrEmpty || m.AssetCount != m.Assets.Length) return false;
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b) || string.IsNullOrEmpty(m.SignatureHex)) return false;

        // Verify Merkle binds — assets themselves are NOT re-verified here
        // (cheap path). AssetLoader does the per-asset signature check.
        var computedRoot = ComputeMerkleRoot(m.Assets);
        if (!string.Equals(computedRoot, m.AssetsMerkleRootBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var hash = Blake2bHash.Hash(CanonicalJson(m), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
