// AL1 — meta.json v1 sidecar shape.
//
// Persisted alongside every asset binary at the leaf revision folder:
//   {root}\{kind}\{family-path}\{name}\v{rev}\meta.json
//
// Wire-format: System.Text.Json default (PascalCase) — same convention as
// every other contract under SharedLibrary.Contracts.
//
// Sealed record · primary-ctor only · no body validators (Lock-Practice rule #6).
// All field-level validation lives in AssetPathContract / AssetMetaV1Validator
// (separate static class, not on the record itself).

using System;

namespace SharedLibrary.Intelligence.Assets.V2;

/// <summary>
/// Sidecar metadata for one asset binary revision.  Reason-trace Ns="asset.meta.v1".
/// </summary>
/// <param name="AssetId">Stable global identifier (Guid v4).</param>
/// <param name="Kind">3D taxonomy classification.</param>
/// <param name="Name">lowercase-snake stable name (e.g. "hero_warrior").</param>
/// <param name="Bcp47">One of the 17 supported BCP-47 tags from <see cref="NativityFamily.NativityFamilyTree"/>.</param>
/// <param name="NativityFamilyPath">Full slash-delimited family path (denormalised echo).</param>
/// <param name="Revision">1-based revision counter; bumps on re-stage.</param>
/// <param name="Sha256">Lower-case 64-char SHA-256 of the asset binary file.</param>
/// <param name="StyleHash">Style-graph hash from upstream renderer (or "default").</param>
/// <param name="CreatedAtUtc">UTC instant the row was minted.</param>
/// <param name="SchemaVersion">Always 1 at AL1.  Bumped on schema break.</param>
public sealed record AssetMetaV1(
    Guid AssetId,
    AssetKind3D Kind,
    string Name,
    string Bcp47,
    string NativityFamilyPath,
    int Revision,
    string Sha256,
    string StyleHash,
    DateTime CreatedAtUtc,
    int SchemaVersion = 1);

/// <summary>
/// Pure-static validator for <see cref="AssetMetaV1"/>.  Reason-traced.
/// Validation lives outside the record per Lock-Practice rule #6.
/// </summary>
public static class AssetMetaV1Validator
{
    private const string Ns = "asset.meta.v1";

    /// <summary>Sealed verdict of one validation pass.</summary>
    public sealed record Verdict(bool IsValid, string Reason);

    /// <summary>Validate one meta record against AL1 invariants.</summary>
    public static Verdict Validate(AssetMetaV1 meta)
    {
        if (meta.AssetId == Guid.Empty)
            return new(false, $"{Ns}: AssetId is empty Guid");
        if (string.IsNullOrWhiteSpace(meta.Name))
            return new(false, $"{Ns}: Name is null or whitespace");
        if (meta.Name != meta.Name.ToLowerInvariant())
            return new(false, $"{Ns}: Name must be lowercase-snake (got '{meta.Name}')");
        if (!NativityFamily.NativityFamilyTree.IsKnownBcp47(meta.Bcp47))
            return new(false, $"{Ns}: unknown bcp47 tag '{meta.Bcp47}'");
        var expectedPath = NativityFamily.NativityFamilyTree.PathOf(meta.Bcp47);
        if (meta.NativityFamilyPath != expectedPath)
            return new(false, $"{Ns}: NativityFamilyPath mismatch (expected '{expectedPath}', got '{meta.NativityFamilyPath}')");
        if (meta.Revision < 1)
            return new(false, $"{Ns}: Revision must be ≥ 1 (got {meta.Revision})");
        if (meta.Sha256 is null || meta.Sha256.Length != 64)
            return new(false, $"{Ns}: Sha256 must be exactly 64 hex chars");
        for (int i = 0; i < meta.Sha256.Length; i++)
        {
            char c = meta.Sha256[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!ok)
                return new(false, $"{Ns}: Sha256 must be lowercase hex (bad char at index {i})");
        }
        if (string.IsNullOrWhiteSpace(meta.StyleHash))
            return new(false, $"{Ns}: StyleHash is null or whitespace");
        if (meta.SchemaVersion != 1)
            return new(false, $"{Ns}: SchemaVersion must be 1 at AL1 (got {meta.SchemaVersion})");
        return new(true, $"{Ns}: ok");
    }
}
