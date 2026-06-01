// Phase A5 — SeedAssetLibrary.
//
// Builds the locked seed library exactly as Phase A5 DoD requires:
//   1 character (protagonist) + 3 props (sword, lamp, book)
//   + 3 environments (battlefield, temple-interior, street).
//
// Each entry is a deterministic placeholder payload signed under
// cinema.rcos.runtime.asset.v1 plus a top-level signed manifest
// (cinema.rcos.runtime.asset.manifest.v1) Merkle-rooted over the 7
// asset hashes in declared order.
//
// Returns (manifest, payloads) so the caller can write payloads to disk
// alongside the JSON manifest. The same (jobId, fixedUtcIso, keys) ->
// same byte output, forever.
//
// Ns: cinema.rcos.runtime.asset.seed

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public static class SeedAssetLibrary
{
    public const string Ns = "cinema.rcos.runtime.asset.seed";
    public const string LibraryId = "bcp-seed-v1";
    public const string LibraryVersion = "1.0.0";

    // 7 declared seed entries. Order is the signature bind — do not reorder.
    public static readonly ImmutableArray<SeedEntry> DeclaredEntries =
        ImmutableArray.Create(
            new SeedEntry("char-protagonist", AssetKind.Character,   "protagonist",       "placeholder-glb-stub",  "bcp-internal", "bcp://seed/v1/char/protagonist"),
            new SeedEntry("prop-sword",       AssetKind.Prop,        "sword",             "placeholder-glb-stub",  "bcp-internal", "bcp://seed/v1/prop/sword"),
            new SeedEntry("prop-lamp",        AssetKind.Prop,        "lamp",              "placeholder-glb-stub",  "bcp-internal", "bcp://seed/v1/prop/lamp"),
            new SeedEntry("prop-book",        AssetKind.Prop,        "book",              "placeholder-glb-stub",  "bcp-internal", "bcp://seed/v1/prop/book"),
            new SeedEntry("env-battlefield",  AssetKind.Environment, "battlefield",       "placeholder-hdri-stub", "bcp-internal", "bcp://seed/v1/env/battlefield"),
            new SeedEntry("env-temple",       AssetKind.Environment, "temple-interior",   "placeholder-hdri-stub", "bcp-internal", "bcp://seed/v1/env/temple-interior"),
            new SeedEntry("env-street",       AssetKind.Environment, "street",            "placeholder-hdri-stub", "bcp-internal", "bcp://seed/v1/env/street")
        );

    public sealed record SeedEntry(
        string AssetId, AssetKind Kind, string Name, string Format, string LicenseTag, string SourceUri);

    public sealed record BuiltLibrary(
        AssetLibraryManifest Manifest,
        ImmutableDictionary<string, byte[]> Payloads);

    public static BuiltLibrary Build(string fixedUtcIso, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(fixedUtcIso)) throw new ArgumentException($"{Ns}:utc-empty", nameof(fixedUtcIso));

        var assets = ImmutableArray.CreateBuilder<LibraryAsset>(DeclaredEntries.Length);
        var payloads = ImmutableDictionary.CreateBuilder<string, byte[]>(StringComparer.Ordinal);

        foreach (var e in DeclaredEntries)
        {
            var bytes = DeterministicPlaceholderAsset.Build(e.AssetId, e.Kind, e.Name, e.Format, e.LicenseTag, e.SourceUri);
            var contentHash = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
            var seedBytes = Encoding.UTF8.GetBytes($"{Ns}:{e.AssetId}|{e.Kind}|{e.Name}|{e.Format}");
            var seedHash = Convert.ToHexString(Blake2bHash.Hash(seedBytes, 32).Digest);

            var unsigned = new LibraryAsset(
                Schema: LibraryAsset.SchemaTag,
                AssetId: e.AssetId,
                Kind: e.Kind,
                Name: e.Name,
                Format: e.Format,
                ContentByteLength: bytes.LongLength,
                ContentBytesHashBlake2b: contentHash,
                LicenseTag: e.LicenseTag,
                SourceUri: e.SourceUri,
                ProducedAtUtcIso: fixedUtcIso,
                SeedHashBlake2b: seedHash,
                AssetHashBlake2b: "", SignatureHex: "");
            var signed = LibraryAssetSigner.Sign(unsigned, d, eExp, n);
            assets.Add(signed);
            payloads.Add(e.AssetId, bytes);
        }

        var signedAssets = assets.MoveToImmutable();
        var merkle = AssetLibraryManifestSigner.ComputeMerkleRoot(signedAssets);
        var libSeedBytes = Encoding.UTF8.GetBytes(
            $"{Ns}:library|{LibraryId}|{LibraryVersion}|{signedAssets.Length}|{fixedUtcIso}");
        var libSeedHash = Convert.ToHexString(Blake2bHash.Hash(libSeedBytes, 32).Digest);

        var unsignedManifest = new AssetLibraryManifest(
            Schema: AssetLibraryManifest.SchemaTag,
            LibraryId: LibraryId,
            Version: LibraryVersion,
            AssetCount: signedAssets.Length,
            Assets: signedAssets,
            AssetsMerkleRootBlake2b: merkle,
            ProducedAtUtcIso: fixedUtcIso,
            SeedHashBlake2b: libSeedHash,
            ManifestHashBlake2b: "", SignatureHex: "");
        var signedManifest = AssetLibraryManifestSigner.Sign(unsignedManifest, d, eExp, n, eExp, n);

        return new BuiltLibrary(signedManifest, payloads.ToImmutable());
    }
}
