// AL9 — Asset Library v2 · ProvenanceRecorder.
//
// Pure-static, stateless seam that turns a <see cref="ProvenanceClaim"/>
// into a persisted <see cref="ProvenanceRecord"/>.  Validates non-default
// arrays, normalises null strings to empty, ensures recorded UTC kind,
// and writes through to the store.  No silent fallback — duplicate
// AssetId throws (provenance is immutable, charter rule #12).
//
// Reason-trace Ns="asset.provenance" echoed in every Reason.

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Provenance;

public static class ProvenanceRecorder
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.provenance";

    /// <summary>
    /// Validate + persist a <see cref="ProvenanceClaim"/> against
    /// <paramref name="store"/> for the given <paramref name="assetId"/>.
    /// Returns the persisted record so callers can echo the reason
    /// into their own trace.
    /// </summary>
    public static ProvenanceRecord Record(
        Guid assetId,
        ProvenanceClaim claim,
        IAssetProvenanceStore store,
        DateTime recordedAtUtc)
    {
        if (assetId == Guid.Empty)
            throw new ArgumentException($"{Ns}: assetId must not be Guid.Empty.", nameof(assetId));
        if (claim is null) throw new ArgumentNullException(nameof(claim));
        if (store is null) throw new ArgumentNullException(nameof(store));
        if (claim.ParentAssetIds.IsDefault)
            throw new ArgumentException($"{Ns}: ParentAssetIds is default; pass ImmutableArray<Guid>.Empty.", nameof(claim));
        if (claim.ClipNeighbourIds.IsDefault)
            throw new ArgumentException($"{Ns}: ClipNeighbourIds is default; pass ImmutableArray<Guid>.Empty.", nameof(claim));
        if (recordedAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException($"{Ns}: recordedAtUtc must be DateTimeKind.Utc.", nameof(recordedAtUtc));

        var normalised = new ProvenanceClaim(
            ParentAssetIds: claim.ParentAssetIds,
            Prompt: claim.Prompt ?? string.Empty,
            ModelId: claim.ModelId ?? string.Empty,
            WeightsHash: claim.WeightsHash ?? string.Empty,
            Seed: claim.Seed,
            ClipNeighbourIds: claim.ClipNeighbourIds);

        var reason =
            $"{Ns}: recorded (assetId={assetId}, parents={normalised.ParentAssetIds.Length}, " +
            $"clipNeighbours={normalised.ClipNeighbourIds.Length}, modelId={(string.IsNullOrEmpty(normalised.ModelId) ? "<n/a>" : normalised.ModelId)}, " +
            $"seed={normalised.Seed})";

        var record = new ProvenanceRecord(
            AssetId: assetId,
            Claim: normalised,
            RecordedAtUtc: recordedAtUtc,
            Reason: reason);

        store.Record(record); // throws on duplicate — immutable provenance
        return record;
    }
}
