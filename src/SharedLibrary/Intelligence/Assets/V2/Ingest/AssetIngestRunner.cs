// Bharat Cinema OS · E6.A4b — Asset ingest runner (deterministic).
//
// Consumes an AssetIngestManifest, validates each row's license tag
// against AssetLicenseAllowlist, and invokes AssetIngestPipeline.Ingest
// for every row. Pure-static, deterministic given identical inputs.

using System;
using System.Collections.Immutable;
using System.Numerics;

namespace SharedLibrary.Intelligence.Assets.V2.Ingest;

public static class AssetIngestRunner
{
    public const string Ns = "cinema.assets.real.ingest.runner";

    public static ImmutableArray<AssetImportReceipt> Run(
        AssetIngestManifest manifest,
        BigInteger d,
        BigInteger e,
        BigInteger n,
        bool overwriteSidecar = false)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(manifest.Source))
        {
            throw new ArgumentException($"{Ns}|manifest-source-required", nameof(manifest));
        }
        if (!AssetLicenseAllowlist.IsKnownSource(manifest.Source))
        {
            throw new InvalidOperationException(
                $"{Ns}|unknown-source|source={manifest.Source}");
        }
        if (manifest.Rows.IsDefault || manifest.Rows.IsEmpty)
        {
            throw new ArgumentException($"{Ns}|manifest-empty", nameof(manifest));
        }

        var builder = ImmutableArray.CreateBuilder<AssetImportReceipt>(manifest.Rows.Length);
        foreach (var row in manifest.Rows)
        {
            if (!AssetLicenseAllowlist.IsAllowed(manifest.Source, row.LicenseTag))
            {
                throw new InvalidOperationException(
                    $"{Ns}|license-not-allowed|source={manifest.Source}|license={row.LicenseTag}|file={row.FilePath}");
            }

            var receipt = AssetIngestPipeline.Ingest(
                row.FilePath, row.Kind, row.SourceUri, row.LicenseTag,
                d, e, n, overwriteSidecar);
            builder.Add(receipt);
        }
        return builder.ToImmutable();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
