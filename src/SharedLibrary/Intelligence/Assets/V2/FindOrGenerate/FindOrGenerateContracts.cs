// AL6 — Asset Library v2 · Find-or-Generate seam contracts.
//
// New surface introduced by AL6:
//   • IAssetFactory             — submits a GenerationSpec, returns bytes
//                                 (or a failure verdict).
//   • IAssetRegistry            — sha-keyed read/write of registered
//                                 assets.  Production = EF row in
//                                 ai.AssetRegistry; tests = in-mem dict.
//   • IAssetBlobStore           — physical bytes → canonical path under
//                                 the library root.  Production = file-
//                                 system; tests = temp dir.
//   • AssetFactoryResult        — sealed 2-verdict union returned from
//                                 IAssetFactory.Submit (Produced |
//                                 Refused).
//   • RegistrationResult        — sealed 2-verdict union returned from
//                                 AssetRegistrar.Register (Created |
//                                 Existing — sha already present, idem-
//                                 potent re-submit).
//
// Pure data + interfaces · sealed records primary-ctor only · reason-
// trace Ns="asset.registrar" enforced by the registrar.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;

/// <summary>
/// What an <see cref="IAssetFactory"/> produced.  <see cref="Bytes"/> is
/// the canonical binary payload (the .bin / .blend / .glb on disk).
/// <see cref="Name"/> may override <see cref="GenerationSpec.Name"/>
/// (factories sometimes coin a stable name).  <see cref="CulturalCues"/>
/// MUST contain every cue the factory baked into the binary so the
/// registrar can persist them; missing cues are not silently inferred.
/// </summary>
public sealed record AssetFactoryProduce(
    ReadOnlyMemory<byte> Bytes,
    string Name,
    ImmutableArray<string> CulturalCues);

/// <summary>Sealed 2-verdict union returned from <see cref="IAssetFactory.Submit"/>.</summary>
public abstract record AssetFactoryResult(string Reason)
{
    /// <summary>Factory delivered bytes; registrar may proceed.</summary>
    public sealed record Produced(AssetFactoryProduce Asset, string Reason)
        : AssetFactoryResult(Reason);

    /// <summary>Factory could not / would not produce.  Caller must NOT silently fallback.</summary>
    public sealed record Refused(string Reason)
        : AssetFactoryResult(Reason);
}

/// <summary>
/// Submitter for a missing asset.  Production wires the AssetFactoryService
/// HTTP client; tests pass a deterministic stub.  Pure-functional from the
/// caller's perspective: same spec → same outcome (modulo time).
/// </summary>
public interface IAssetFactory
{
    AssetFactoryResult Submit(GenerationSpec spec);
}

/// <summary>
/// SHA-keyed read/write of the asset registry.  Production binds an EF
/// repository over <c>ai.AssetRegistry</c>; tests pass an in-memory
/// dictionary.  All methods MUST be thread-safe.
/// </summary>
public interface IAssetRegistry
{
    /// <summary>Look up a candidate by SHA-256 hex (lowercase).  Null = miss.</summary>
    AssetCandidate? TryGetBySha(string sha256);

    /// <summary>
    /// Add a candidate.  Must throw if a different candidate already
    /// occupies the same SHA-256 — registrar's idempotency relies on
    /// the sha being a primary key.
    /// </summary>
    void Add(string sha256, AssetCandidate candidate);

    /// <summary>Snapshot of every registered candidate (for re-search loops).</summary>
    IReadOnlyList<AssetCandidate> All();
}

/// <summary>
/// Physical storage for asset bytes.  Production = filesystem under
/// <c>${BHARAT_ASSETS}</c>; tests = temp directory.  The blob store is
/// content-addressed by the sha256 to keep the registrar's idempotency
/// guarantee even if the canonical RelativePath is recomputed differently
/// across revisions.
/// </summary>
public interface IAssetBlobStore
{
    /// <summary>Returns true iff this sha already has bytes on disk.</summary>
    bool Exists(string sha256);

    /// <summary>
    /// Persist the bytes for this sha at the given canonical relative path.
    /// Idempotent — calling twice with the same (sha, bytes) is a no-op.
    /// </summary>
    void Write(string sha256, string relativePath, ReadOnlyMemory<byte> bytes);
}

/// <summary>Sealed 2-verdict union returned from <c>AssetRegistrar.Register</c>.</summary>
public abstract record RegistrationResult(string Reason)
{
    /// <summary>A new row was created in the registry.</summary>
    public sealed record Created(AssetCandidate Candidate, string Sha256, string Reason)
        : RegistrationResult(Reason);

    /// <summary>Sha was already present — idempotent re-submit; existing row returned.</summary>
    public sealed record Existing(AssetCandidate Candidate, string Sha256, string Reason)
        : RegistrationResult(Reason);
}
