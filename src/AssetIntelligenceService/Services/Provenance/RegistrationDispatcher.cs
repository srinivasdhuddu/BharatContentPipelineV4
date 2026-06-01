// ALS2-5 — Provenance write-back at dispatcher.
//
// Pure-static, stateless helper that pairs a registration write
// (AssetRegistrar.Register OR a direct IAssetRegistry.Add for scanner-
// staged bootstrap rows) with an immediate ProvenanceRecorder.Record
// call.  Charter rule: an asset without provenance is a loud test
// failure; the static analyser ProvenanceCallSiteCoverageTests asserts
// that every Register/Add call site in this service routes through
// here.
//
// Two entry-points — both succeed-or-throw, no silent fallback:
//
//   1. RegisterFromFactoryWithProvenance(produce, spec, registry,
//      blobs, store, claim, recordedAtUtc)
//        — wraps the AssetRegistrar.Register flow that turns factory
//          bytes into a registered candidate.  On Created, immediately
//          records provenance for the new AssetId.  On Existing
//          (idempotent re-submit), does NOT re-record (provenance is
//          one-shot per AssetId per ProvenanceRecorder contract).
//
//   2. RegisterFromScannerWithProvenance(sha, candidate, bytes, blobs,
//      registry, store, claim, recordedAtUtc)
//        — bootstrap path: adds an operator-staged candidate to the
//          registry, mirrors bytes into the blob store, and records
//          provenance.  Idempotent: if registry already has the sha,
//          neither the registry nor the provenance store is touched.
//
// Reason-trace Ns="asset.provenance.dispatch" echoed in every Reason.

using System;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace AssetIntelligenceService.Services.Provenance;

public static class RegistrationDispatcher
{
    public const string Ns = "asset.provenance.dispatch";

    /// <summary>
    /// Factory-bytes path: route through <see cref="AssetRegistrar.Register"/>
    /// then immediately record provenance on <see cref="RegistrationResult.Created"/>.
    /// On <see cref="RegistrationResult.Existing"/> the existing provenance row
    /// (recorded at original creation) is left alone — provenance is immutable.
    /// </summary>
    public static RegistrationDispatchResult RegisterFromFactoryWithProvenance(
        AssetFactoryProduce produce,
        GenerationSpec spec,
        IAssetRegistry registry,
        IAssetBlobStore blobs,
        IAssetProvenanceStore provenance,
        ProvenanceClaim claim,
        DateTime recordedAtUtc)
    {
        if (produce is null) throw new ArgumentNullException(nameof(produce));
        if (spec is null) throw new ArgumentNullException(nameof(spec));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (blobs is null) throw new ArgumentNullException(nameof(blobs));
        if (provenance is null) throw new ArgumentNullException(nameof(provenance));
        if (claim is null) throw new ArgumentNullException(nameof(claim));

        var registration = AssetRegistrar.Register(produce, spec, registry, blobs);

        ProvenanceRecord? recorded = null;
        if (registration is RegistrationResult.Created created)
        {
            recorded = ProvenanceRecorder.Record(created.Candidate.AssetId, claim, provenance, recordedAtUtc);
        }

        var reason = registration switch
        {
            RegistrationResult.Created c =>
                $"{Ns}: factory→registered+provenance assetId={c.Candidate.AssetId} sha={c.Sha256[..12]}…",
            RegistrationResult.Existing e =>
                $"{Ns}: factory→idempotent (sha already registered) assetId={e.Candidate.AssetId} sha={e.Sha256[..12]}… provenance not re-recorded",
            _ => $"{Ns}: factory→unknown registration verdict {registration.GetType().Name}",
        };

        return new RegistrationDispatchResult(registration, recorded, reason);
    }

    /// <summary>
    /// Scanner-bootstrap path: add a pre-built <see cref="AssetCandidate"/>
    /// (sha + bytes are operator-staged on disk) to the registry and blob
    /// store, then record provenance.  Idempotent on sha — a second call for
    /// the same sha returns <see cref="ScannerOutcome.AlreadyKnown"/> with no
    /// side-effects on registry / blobs / provenance.
    /// </summary>
    public static RegistrationDispatchResult RegisterFromScannerWithProvenance(
        string sha256,
        AssetCandidate candidate,
        ReadOnlyMemory<byte> bytes,
        string canonicalRelativePath,
        IAssetRegistry registry,
        IAssetBlobStore blobs,
        IAssetProvenanceStore provenance,
        ProvenanceClaim claim,
        DateTime recordedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(sha256)) throw new ArgumentNullException(nameof(sha256));
        if (candidate is null) throw new ArgumentNullException(nameof(candidate));
        if (string.IsNullOrWhiteSpace(canonicalRelativePath)) throw new ArgumentNullException(nameof(canonicalRelativePath));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (blobs is null) throw new ArgumentNullException(nameof(blobs));
        if (provenance is null) throw new ArgumentNullException(nameof(provenance));
        if (claim is null) throw new ArgumentNullException(nameof(claim));

        var existing = registry.TryGetBySha(sha256);
        if (existing is not null)
        {
            return new RegistrationDispatchResult(
                Registration: new RegistrationResult.Existing(
                    Candidate: existing,
                    Sha256: sha256,
                    Reason: $"{Ns}: scanner→idempotent (sha already registered) assetId={existing.AssetId} sha={sha256[..12]}…"),
                Provenance: null,
                Reason: $"{Ns}: scanner→idempotent assetId={existing.AssetId} sha={sha256[..12]}… provenance not re-recorded");
        }

        registry.Add(sha256, candidate);
        if (!blobs.Exists(sha256) && !bytes.IsEmpty)
        {
            blobs.Write(sha256, canonicalRelativePath, bytes);
        }

        var recorded = ProvenanceRecorder.Record(candidate.AssetId, claim, provenance, recordedAtUtc);

        return new RegistrationDispatchResult(
            Registration: new RegistrationResult.Created(
                Candidate: candidate,
                Sha256: sha256,
                Reason: $"{Ns}: scanner→registered+provenance assetId={candidate.AssetId} sha={sha256[..12]}…"),
            Provenance: recorded,
            Reason: $"{Ns}: scanner→registered+provenance assetId={candidate.AssetId} sha={sha256[..12]}…");
    }
}

/// <summary>
/// Combined verdict from a dispatcher-paired registration.  When
/// <see cref="Registration"/> is <see cref="RegistrationResult.Created"/>,
/// <see cref="Provenance"/> is the freshly recorded row; for an Existing
/// (idempotent) registration <see cref="Provenance"/> is null and the
/// existing provenance row (if any) is left untouched.
/// </summary>
public sealed record RegistrationDispatchResult(
    RegistrationResult Registration,
    ProvenanceRecord? Provenance,
    string Reason);
