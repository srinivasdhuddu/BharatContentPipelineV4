// Phase A5 — sealed signed library-asset record.
//
// One signed descriptor per asset. The actual bytes ship alongside in
// AssetLibraryManifest.AssetPayloads (or on disk under
// samples/asset-library/v1/<assetId>.bin). The descriptor binds:
//   - kind + name + format tag
//   - content bytes Blake2b hash + byte length
//   - license tag + source URI (provenance honesty)
//   - seed hash (deterministic identity from {kind|name|format})
//   - signed under cinema.rcos.runtime.asset.v1.
//
// On this dev host the byte payloads are deterministic placeholders
// produced by DeterministicPlaceholderAsset.Build — text envelopes
// starting "BCP-ASSET-STUB" so reviewers can `cat` them and confirm
// the fallback path. The schema is identical for real GLB / HDRI
// payloads — only the bytes and format tag change.

namespace SharedLibrary.Intelligence.Runtime.Asset.V1;

public sealed record LibraryAsset(
    string Schema,
    string AssetId,
    AssetKind Kind,
    string Name,
    string Format,
    long ContentByteLength,
    string ContentBytesHashBlake2b,
    string LicenseTag,
    string SourceUri,
    string ProducedAtUtcIso,
    string SeedHashBlake2b,
    string AssetHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.runtime.asset.v1";
}
