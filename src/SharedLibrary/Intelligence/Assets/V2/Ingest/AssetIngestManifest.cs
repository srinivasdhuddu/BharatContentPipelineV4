// Bharat Cinema OS · E6.A4b — Asset ingest manifest schema.
//
// One per ingest run. PS1 fetcher scripts produce this JSON; the
// AssetIngestRunner consumes it deterministically.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Ingest;

public sealed record AssetIngestManifestRow(
    string FilePath,
    AssetKind3D Kind,
    string SourceUri,
    string LicenseTag);

public sealed record AssetIngestManifest(
    string Schema,
    string Source,
    ImmutableArray<AssetIngestManifestRow> Rows)
{
    public const string SchemaTag = "cinema.assets.ingest.manifest.v1";
}
