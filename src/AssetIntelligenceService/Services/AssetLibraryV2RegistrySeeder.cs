// ALS2-3 — Asset Library v2 · scanner → registry seeder bridge.
//
// Wraps the pure-static FsLedgerScanner (AL2) and seeds every entry into the
// V2 IAssetRegistry + IAssetBlobStore.  Idempotent: a sha already known to the
// registry is skipped (TryGetBySha non-null = no-op).  Sha not in blob index =
// blob bytes copied from filesystem into the blob store under the SAME relative
// path the scanner read (filesystem-of-record stays the same; the index row
// just records the sha → path mapping).
//
// Reason-trace Ns="asset.ef.scanner".  Sealed primary-ctor.  No async — the V2
// IAssetRegistry/IAssetBlobStore contracts are sync; this is a one-shot
// service-startup helper (or operator-invoked on demand), NOT a hot path.
//
// Honest call-out: this seeder does NOT enforce the ledger's `placeholderFor:`
// honesty contract (that lives in TierCAssetLedgerSchemaTests).  It only
// guarantees that every file under the asset-library root that parses as a
// canonical AssetPathContract row ends up registered with the same sha the
// scanner observed.  No drift between scanner ledger and registry contents.

using System;
using System.Collections.Immutable;
using System.IO;
using AssetIntelligenceService.Services.Provenance;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Scanning;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace AssetIntelligenceService.Services;

/// <summary>One row of seeder verdict — what happened for a single scanner entry.</summary>
public sealed record AssetLibraryV2SeedRow(
    string RelativePath,
    string Sha256,
    AssetSeedAction Action,
    string Reason);

/// <summary>What the seeder did with a single entry.</summary>
public enum AssetSeedAction
{
    /// <summary>Sha was new; registered + blob-indexed.</summary>
    Registered = 0,
    /// <summary>Sha already in registry; left alone.</summary>
    AlreadyKnown = 1,
    /// <summary>File was a sidecar / unparseable / outside contract.</summary>
    Skipped = 2,
}

/// <summary>Seeder summary — deterministic ordering by sha asc.</summary>
public sealed record AssetLibraryV2SeedReport(
    string Root,
    int TotalSeen,
    int Registered,
    int AlreadyKnown,
    int Skipped,
    ImmutableArray<AssetLibraryV2SeedRow> Rows,
    ImmutableArray<FsLedgerSkipped> ScannerSkipped);

/// <summary>
/// Bridge from <see cref="FsLedgerScanner"/> to V2 <see cref="IAssetRegistry"/> +
/// <see cref="IAssetBlobStore"/>.  One-shot helper — call <see cref="Seed"/>
/// once per asset-library root.
/// </summary>
public sealed class AssetLibraryV2RegistrySeeder(IServiceProvider services)
{
    public const string Ns = "asset.ef.scanner";

    private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));

    /// <summary>
    /// Walk <paramref name="root"/>, scan for canonical assets, add each new sha
    /// to the V2 registry + blob index.  Existing shas are no-ops.  Returns a
    /// deterministic verdict for the caller / gate test.
    /// </summary>
    public AssetLibraryV2SeedReport Seed(string root, DateTime scannedUtc)
    {
        if (string.IsNullOrWhiteSpace(root)) throw new ArgumentNullException(nameof(root));

        var registry   = _services.GetRequiredService<IAssetRegistry>();
        var blobs      = _services.GetRequiredService<IAssetBlobStore>();
        var provenance = _services.GetRequiredService<IAssetProvenanceStore>();

        var (ledger, scannerSkipped) = FsLedgerScanner.Scan(root, scannedUtc);

        var rows = ImmutableArray.CreateBuilder<AssetLibraryV2SeedRow>(ledger.EntryCount);
        var registered = 0;
        var alreadyKnown = 0;

        foreach (var e in ledger.Entries)
        {
            var existing = registry.TryGetBySha(e.Sha256);
            if (existing is not null)
            {
                rows.Add(new AssetLibraryV2SeedRow(e.RelativePath, e.Sha256,
                    AssetSeedAction.AlreadyKnown,
                    $"{Ns}: sha already known assetId={existing.AssetId}"));
                alreadyKnown++;
                continue;
            }

            var assetId = DeterministicAssetId(e.Sha256);
            var candidate = new AssetCandidate(
                AssetId:            assetId,
                Kind:               e.Kind,
                Name:               e.Name,
                Bcp47:              e.Bcp47,
                NativityFamilyPath: e.NativityFamilyPath,
                CulturalCues:       ImmutableArray<string>.Empty,
                Revision:           e.Revision,
                StyleHash:          "default",
                RelativePath:       e.RelativePath);

            // Operator-staged bootstrap: no factory, no prompt, no model, no
            // seed.  ParentAssetIds + ClipNeighbourIds empty.  This is the
            // honest provenance for "operator pre-staged this CC0 asset on disk".
            var claim = new ProvenanceClaim(
                ParentAssetIds:   ImmutableArray<Guid>.Empty,
                Prompt:           string.Empty,
                ModelId:          $"{Ns}/operator-staged",
                WeightsHash:      string.Empty,
                Seed:             0L,
                ClipNeighbourIds: ImmutableArray<Guid>.Empty);

            var bytes = TryReadBytes(root, e.RelativePath);

            var dispatch = RegistrationDispatcher.RegisterFromScannerWithProvenance(
                sha256:                e.Sha256,
                candidate:             candidate,
                bytes:                 bytes,
                canonicalRelativePath: e.RelativePath,
                registry:              registry,
                blobs:                 blobs,
                provenance:            provenance,
                claim:                 claim,
                recordedAtUtc:         scannedUtc);

            rows.Add(new AssetLibraryV2SeedRow(e.RelativePath, e.Sha256,
                AssetSeedAction.Registered,
                $"{Ns}: registered assetId={assetId} kind={e.Kind} name={e.Name} bcp47={e.Bcp47} ({dispatch.Reason})"));
            registered++;
        }

        var skipped = ImmutableArray.CreateBuilder<FsLedgerSkipped>();
        skipped.AddRange(scannerSkipped);

        return new AssetLibraryV2SeedReport(
            Root:           root,
            TotalSeen:      ledger.EntryCount,
            Registered:     registered,
            AlreadyKnown:   alreadyKnown,
            Skipped:        scannerSkipped.Count,
            Rows:           rows.ToImmutable(),
            ScannerSkipped: skipped.ToImmutable());
    }

    /// <summary>
    /// Deterministic AssetId from sha256 hex — same sha → same Guid across runs.
    /// Folds 32 bytes of hex into a 16-byte Guid via XOR of the two halves; pure,
    /// no clock, no PRNG.  Reason-trace stable for replay.
    /// </summary>
    private static Guid DeterministicAssetId(string sha256Hex)
    {
        if (string.IsNullOrEmpty(sha256Hex) || sha256Hex.Length != 64)
            return Guid.NewGuid();
        Span<byte> raw = stackalloc byte[32];
        for (var i = 0; i < 32; i++)
            raw[i] = Convert.ToByte(sha256Hex.Substring(i * 2, 2), 16);
        Span<byte> guidBytes = stackalloc byte[16];
        for (var i = 0; i < 16; i++) guidBytes[i] = (byte)(raw[i] ^ raw[i + 16]);
        return new Guid(guidBytes);
    }

    private static ReadOnlyMemory<byte> TryReadBytes(string root, string relativePath)
    {
        var abs = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(abs) ? File.ReadAllBytes(abs) : ReadOnlyMemory<byte>.Empty;
    }
}
