// Bharat Cinema OS · E6.A4a — Asset import receipt (sealed record).

namespace SharedLibrary.Intelligence.Assets.V2.Ingest;

using SharedLibrary.Intelligence.Assets.V2.Ledger;

/// <summary>
/// Receipt emitted by the asset ingest pipeline. Carries the full
/// signed ledger entry plus ingest metadata (file path and sidecar
/// path). Schema v1.
/// </summary>
public sealed record AssetImportReceipt(
    string Schema,
    string FilePath,
    string SidecarPath,
    AssetLedgerEntry LedgerEntry,
    string Reason)
{
    public const string SchemaTag = "cinema.assets.ingest.receipt.v1";
}
