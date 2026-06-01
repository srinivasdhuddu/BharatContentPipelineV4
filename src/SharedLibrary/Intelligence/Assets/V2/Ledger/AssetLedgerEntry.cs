// Bharat Cinema OS · E6.A3 — Asset ledger entry (signed).

namespace SharedLibrary.Intelligence.Assets.V2.Ledger;

/// <summary>
/// One signed entry in the asset ledger. Schema v1. Pure data;
/// signed via <see cref="AssetLedgerSigner"/>.
/// CIL #5 satisfied at the asset layer.
/// </summary>
public sealed record AssetLedgerEntry(
    string Schema,
    string DedupKey,
    AssetKind3D Kind,
    string ContentSha256Hex,
    string SourceUri,
    string LicenseTag,
    long SizeBytes,
    string ContentHashBlake2b,
    string SignatureHex,
    string Reason)
{
    public const string SchemaTag = "cinema.assets.ledger.entry.v1";
}
