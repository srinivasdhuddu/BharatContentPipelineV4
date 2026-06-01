// AL4 — Asset Library v2 · search contracts.
//
// 4-verdict union returned from AssetSearcher:
//   • Hit                  — exact-nativity find, score ≥ 60.
//   • DegradedHit          — family-climb find or score 1..59. Carries ascend distance.
//   • GenerationRequired   — no candidate survives ranking; caller must enqueue.
//   • HardBlocked          — every candidate eliminated by a hard-block cue.
//
// Pure-static · stateless · reason-traced.  Sealed records, primary-ctor only.
// All fields PascalCase (System.Text.Json default) per ADR-0006.

using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Search;

/// <summary>
/// One asset row visible to the searcher.  Carries enough denormalised metadata
/// that finders + rankers stay pure (no EF / IO inside the hot path).
/// </summary>
/// <param name="AssetId">Stable global identifier.</param>
/// <param name="Kind">3D taxonomy classification.</param>
/// <param name="Name">lowercase-snake stable name.</param>
/// <param name="Bcp47">Leaf BCP-47 tag (one of the 17).</param>
/// <param name="NativityFamilyPath">Denormalised path (e.g. "universal/indic/indo-aryan/hi-IN").</param>
/// <param name="CulturalCues">Lowercase-snake cue tags pre-parsed from CulturalCueJson.</param>
/// <param name="Revision">1-based revision counter.</param>
/// <param name="StyleHash">Style-graph hash; "default" if unset.</param>
/// <param name="RelativePath">Library-relative on-disk path (canonical).</param>
public sealed record AssetCandidate(
    System.Guid AssetId,
    AssetKind3D Kind,
    string Name,
    string Bcp47,
    string NativityFamilyPath,
    ImmutableArray<string> CulturalCues,
    int Revision,
    string StyleHash,
    string RelativePath);

/// <summary>
/// Search input.  Caller asks "give me a (Kind, Bcp47) asset; ideally matching
/// these required cues; never matching these hard-block cues."
/// </summary>
/// <param name="Kind">Required asset KIND.</param>
/// <param name="Bcp47">Target BCP-47 (must be one of the 17 known).</param>
/// <param name="Name">Optional stable name filter; null = any name in (Kind, Bcp47).</param>
/// <param name="StyleHash">Optional style-graph filter; null = any.</param>
/// <param name="RequiredCues">Cues we'd like to match (cue-affinity drives the score).</param>
/// <param name="HardBlockedCues">Cues that immediately disqualify a candidate.</param>
public sealed record AssetSearchSpec(
    AssetKind3D Kind,
    string Bcp47,
    string? Name,
    string? StyleHash,
    ImmutableArray<string> RequiredCues,
    ImmutableArray<string> HardBlockedCues);

/// <summary>
/// What the caller needs the generator to produce when no candidate survives.
/// Mirrors <see cref="AssetSearchSpec"/> but is a request-side record.
/// </summary>
public sealed record GenerationSpec(
    AssetKind3D Kind,
    string Bcp47,
    string? Name,
    string? StyleHash,
    ImmutableArray<string> RequiredCues);

/// <summary>
/// Sealed 4-verdict union returned from <c>AssetSearcher.Search</c>.
/// </summary>
public abstract record AssetSearchVerdict(string Reason)
{
    /// <summary>Exact-nativity find with score ≥ Hit threshold (default 60).</summary>
    public sealed record Hit(
        AssetCandidate Candidate,
        int Score,
        string Reason) : AssetSearchVerdict(Reason);

    /// <summary>
    /// Either family-climbed or below Hit threshold (still ≥ 1).
    /// <see cref="AscendDistance"/> = 0 → in-leaf degraded;
    /// > 0 → climbed N family levels.
    /// </summary>
    public sealed record DegradedHit(
        AssetCandidate Candidate,
        int Score,
        int AscendDistance,
        string Reason) : AssetSearchVerdict(Reason);

    /// <summary>No candidate survived; caller must <c>IAssetFactory.Submit(GenerationSpec)</c>.</summary>
    public sealed record GenerationRequired(
        GenerationSpec Spec,
        string Reason) : AssetSearchVerdict(Reason);

    /// <summary>Every candidate eliminated by a hard-block cue.  Generation NOT auto-allowed.</summary>
    public sealed record HardBlocked(
        IReadOnlyList<System.Guid> BlockedAssetIds,
        string Reason) : AssetSearchVerdict(Reason);
}

/// <summary>
/// Pure-functional candidate source.  Production wires EF; tests pass an
/// in-memory list.  Ns="asset.search.source".
/// </summary>
public interface IAssetCandidateSource
{
    /// <summary>All candidates of this KIND (any nativity, any name).  Read-only.</summary>
    ImmutableArray<AssetCandidate> ListByKind(AssetKind3D kind);

    /// <summary>
    /// Fast-path lookup by (Kind, Bcp47).  Default = filter <see cref="ListByKind"/>;
    /// production indexes override for O(1).  Used by <c>AssetSearcher</c> hot path.
    /// </summary>
    ImmutableArray<AssetCandidate> ListByKindAndBcp47(AssetKind3D kind, string bcp47)
    {
        var all = ListByKind(kind);
        if (all.IsDefaultOrEmpty) return ImmutableArray<AssetCandidate>.Empty;
        var b = ImmutableArray.CreateBuilder<AssetCandidate>();
        for (int i = 0; i < all.Length; i++)
            if (string.Equals(all[i].Bcp47, bcp47, System.StringComparison.Ordinal))
                b.Add(all[i]);
        return b.ToImmutable();
    }
}
