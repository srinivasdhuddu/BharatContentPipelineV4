// AL9 — Asset Library v2 · Provenance Chain contracts.
//
// Pure data + interfaces.  Sealed records, primary-ctor only.  No
// EF / DbContext touch at this phase — production binding goes
// downstream against ai.AssetProvenance; tests use the in-mem store
// from AssetLibraryV9DriftAndProvenanceTests.
//
// Reason-trace namespaces:
//   • asset.provenance — records written by ProvenanceRecorder
//   • asset.provenance.query — descendant-walk traces

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Provenance;

/// <summary>
/// Frozen claim about how an asset came to be.  All arrays are
/// non-default — callers pass empty arrays where there is no value.
///
/// <list type="bullet">
///   <item><see cref="ParentAssetIds"/> — ancestors this asset was
///   derived from (style transfer, retex, motion-capture from rig X, …).</item>
///   <item><see cref="Prompt"/> — verbatim text prompt fed to the
///   generator.  Empty string if the asset is operator-staged.</item>
///   <item><see cref="ModelId"/> — generator id (e.g. "blender-eevee-next-4.2",
///   "tripo-3d-1.0").  Empty string if N/A.</item>
///   <item><see cref="WeightsHash"/> — sha-256 hex of model weights at
///   the time of generation (frozen).  Empty string if N/A.</item>
///   <item><see cref="Seed"/> — RNG seed actually used.  0 if N/A.</item>
///   <item><see cref="ClipNeighbourIds"/> — assets retrieved by CLIP
///   similarity that biased the generation; the "siblings" of this
///   asset in latent space.</item>
/// </list>
/// </summary>
public sealed record ProvenanceClaim(
    ImmutableArray<Guid> ParentAssetIds,
    string Prompt,
    string ModelId,
    string WeightsHash,
    long Seed,
    ImmutableArray<Guid> ClipNeighbourIds);

/// <summary>
/// Persisted provenance row, returned by
/// <see cref="IAssetProvenanceStore.TryGet"/>.  Emitted by
/// <see cref="ProvenanceRecorder.Record"/>; never mutated after write.
/// </summary>
public sealed record ProvenanceRecord(
    Guid AssetId,
    ProvenanceClaim Claim,
    DateTime RecordedAtUtc,
    string Reason);

/// <summary>
/// Append + query store for provenance records.  Production binds
/// EF over <c>ai.AssetProvenance</c>; tests pass an in-mem dict.  All
/// methods MUST be thread-safe.  <see cref="Record"/> is one-shot per
/// AssetId — re-recording the same id throws (provenance is immutable).
/// </summary>
public interface IAssetProvenanceStore
{
    /// <summary>Insert a brand-new record.  Throws if the AssetId is already present.</summary>
    void Record(ProvenanceRecord record);

    /// <summary>Return the record for <paramref name="assetId"/> or null.</summary>
    ProvenanceRecord? TryGet(Guid assetId);

    /// <summary>
    /// Walk the provenance graph downwards from <paramref name="rootAssetId"/>:
    /// every recorded asset whose <see cref="ProvenanceClaim.ParentAssetIds"/>
    /// transitively contains the root.  Excludes the root itself.  Cycle-safe.
    /// </summary>
    ImmutableArray<Guid> GetDescendants(Guid rootAssetId);

    /// <summary>Snapshot of every record in insertion order.</summary>
    IReadOnlyList<ProvenanceRecord> All();
}
