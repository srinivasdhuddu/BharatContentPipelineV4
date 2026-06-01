// AL6 — Asset Library v2 · AssetRegistrar.
//
// Pure-static, stateless seam that turns an <see cref="AssetFactoryProduce"/>
// into a registered <see cref="AssetCandidate"/> via:
//   1. SHA-256 of the bytes (lowercase hex) — the idempotency key.
//   2. If <see cref="IAssetRegistry.TryGetBySha"/> hits → return Existing.
//   3. Else: write bytes via blob store, insert row in registry, return Created.
//
// Reason-trace Ns="asset.registrar" echoed in every Reason.  No silent
// fallback — caller must distinguish Created vs Existing to decide
// whether to log "regenerated" vs "deduped".  Sealed records, primary-
// ctor only.  Charter rule #7 honoured (honest verdict on idempotency).

using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;

public static class AssetRegistrar
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.registrar";

    /// <summary>
    /// Register the bytes produced by an <see cref="IAssetFactory"/> against
    /// the given <paramref name="spec"/>.  Sha-keyed idempotent: a re-submit
    /// of the same bytes returns the original <see cref="AssetCandidate"/>
    /// without duplicating the row or rewriting the blob.
    /// </summary>
    public static RegistrationResult Register(
        AssetFactoryProduce produce,
        GenerationSpec spec,
        IAssetRegistry registry,
        IAssetBlobStore blobs)
    {
        if (produce is null) throw new ArgumentNullException(nameof(produce));
        if (spec is null) throw new ArgumentNullException(nameof(spec));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (blobs is null) throw new ArgumentNullException(nameof(blobs));
        if (produce.Bytes.IsEmpty)
            throw new ArgumentException($"{Ns}: factory produced 0 bytes — refusing to register.");

        var sha = ComputeSha256Hex(produce.Bytes.Span);

        var existing = registry.TryGetBySha(sha);
        if (existing is not null)
        {
            return new RegistrationResult.Existing(
                Candidate: existing,
                Sha256: sha,
                Reason: $"{Ns}: idempotent re-register (sha={sha[..12]}…), kind={existing.Kind}, name={existing.Name}");
        }

        var name = string.IsNullOrWhiteSpace(produce.Name) ? (spec.Name ?? "anonymous") : produce.Name;
        var styleHash = spec.StyleHash ?? "default";
        var nativityPath = NativityFamily.NativityFamilyTree.PathOf(spec.Bcp47);
        var revision = 1;
        var relPath = BuildCanonicalPath(spec.Kind, nativityPath, name, revision);

        var candidate = new AssetCandidate(
            AssetId: Guid.NewGuid(),
            Kind: spec.Kind,
            Name: name,
            Bcp47: spec.Bcp47,
            NativityFamilyPath: nativityPath,
            CulturalCues: produce.CulturalCues.IsDefault ? ImmutableArray<string>.Empty : produce.CulturalCues,
            Revision: revision,
            StyleHash: styleHash,
            RelativePath: relPath);

        // Blob first, registry second.  If blob write fails the registry
        // stays clean (no orphan row).  If registry add fails after blob
        // write the blob is a harmless content-addressed leftover that the
        // next successful re-submit will dedupe via Exists check.
        if (!blobs.Exists(sha))
            blobs.Write(sha, relPath, produce.Bytes);

        registry.Add(sha, candidate);

        return new RegistrationResult.Created(
            Candidate: candidate,
            Sha256: sha,
            Reason: $"{Ns}: created (sha={sha[..12]}…), kind={candidate.Kind}, name={candidate.Name}, path={relPath}");
    }

    /// <summary>
    /// Lowercase-hex SHA-256.  Pure function — same input bytes always
    /// produce the same digest, which is the registrar's idempotency rail.
    /// </summary>
    public static string ComputeSha256Hex(ReadOnlySpan<byte> bytes)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Canonical relative path layout (mirrors AL1 path contract):
    ///   <c>{kind}/{nativityPath-with-_}/{name}/v{revision}/{name}.bin</c>.
    /// </summary>
    public static string BuildCanonicalPath(
        AssetKind3D kind, string nativityPath, string name, int revision)
    {
        var folder = kind.ToFolderName();
        var nat = nativityPath.Replace('/', '_');
        return $"{folder}/{nat}/{name}/v{revision}/{name}.bin";
    }
}
