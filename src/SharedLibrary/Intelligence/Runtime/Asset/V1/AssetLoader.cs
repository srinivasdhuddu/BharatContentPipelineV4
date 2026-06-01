// Phase A5 — AssetLoader.
//
// Verify-or-throw loader. Refuses anything that fails:
//   - manifest signature verify,
//   - manifest Merkle root recompute,
//   - per-asset signature verify,
//   - payload bytes hash != asset.ContentBytesHashBlake2b.
//
// This is the gate that satisfies DoD: "loader rejects unsigned assets".
//
// Ns: cinema.rcos.runtime.asset.loader

using System;
using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public static class AssetLoader
{
    public const string Ns = "cinema.rcos.runtime.asset.loader";

    public static LibraryAsset Load(
        AssetLibraryManifest manifest,
        IReadOnlyDictionary<string, byte[]> payloads,
        string assetId,
        BigInteger eExp, BigInteger n)
    {
        if (manifest is null) throw new ArgumentNullException(nameof(manifest));
        if (payloads is null) throw new ArgumentNullException(nameof(payloads));
        if (string.IsNullOrWhiteSpace(assetId)) throw new ArgumentException(R("asset-id-empty"), nameof(assetId));

        if (!AssetLibraryManifestSigner.Verify(manifest, eExp, n))
            throw new InvalidOperationException(R("manifest-verify-failed"));

        LibraryAsset? found = null;
        foreach (var a in manifest.Assets)
        {
            if (string.Equals(a.AssetId, assetId, StringComparison.Ordinal))
            {
                found = a;
                break;
            }
        }
        if (found is null)
            throw new InvalidOperationException(R($"asset-not-in-manifest:{assetId}"));

        if (!LibraryAssetSigner.Verify(found, eExp, n))
            throw new InvalidOperationException(R($"asset-verify-failed:{assetId}"));

        if (!payloads.TryGetValue(assetId, out var bytes) || bytes is null)
            throw new InvalidOperationException(R($"payload-missing:{assetId}"));

        var actual = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
        if (!string.Equals(actual, found.ContentBytesHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(R($"payload-hash-mismatch:{assetId}|{actual}!={found.ContentBytesHashBlake2b}"));
        if (bytes.LongLength != found.ContentByteLength)
            throw new InvalidOperationException(R($"payload-length-mismatch:{assetId}|{bytes.LongLength}!={found.ContentByteLength}"));

        return found;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
