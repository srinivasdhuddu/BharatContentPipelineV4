// Phase A5 — AssetLibraryManifest: signed Merkle-rooted container over
// the seed library (1 character + 3 props + 3 environments).

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public sealed record AssetLibraryManifest(
    string Schema,
    string LibraryId,
    string Version,
    int AssetCount,
    ImmutableArray<LibraryAsset> Assets,
    string AssetsMerkleRootBlake2b,
    string ProducedAtUtcIso,
    string SeedHashBlake2b,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.runtime.asset.manifest.v1";
}
