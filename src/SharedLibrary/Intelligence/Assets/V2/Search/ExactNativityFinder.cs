// AL4 — ExactNativityFinder.
//
// Stage-1 finder.  Filters candidates whose Bcp47 == spec.Bcp47 AND
// (spec.Name is null || candidate.Name == spec.Name) AND
// (spec.StyleHash is null || candidate.StyleHash == spec.StyleHash) AND
// candidate.Kind == spec.Kind.
//
// Pure-static · stateless · reason-traced.  Ns="asset.search.exact".

using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Search;

/// <summary>
/// Pure-static finder for exact-nativity candidates (ascend distance = 0).
/// </summary>
public static class ExactNativityFinder
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.search.exact";

    /// <summary>
    /// Return all candidates whose (Kind, Bcp47[, Name][, StyleHash]) matches the spec.
    /// Order = source order (the source is responsible for any global determinism).
    /// </summary>
    public static ImmutableArray<AssetCandidate> Find(
        IReadOnlyList<AssetCandidate> pool,
        AssetSearchSpec spec)
    {
        if (pool is null || pool.Count == 0)
            return ImmutableArray<AssetCandidate>.Empty;

        var b = ImmutableArray.CreateBuilder<AssetCandidate>();
        for (int i = 0; i < pool.Count; i++)
        {
            var c = pool[i];
            if (c.Kind != spec.Kind) continue;
            if (!string.Equals(c.Bcp47, spec.Bcp47, System.StringComparison.Ordinal)) continue;
            if (spec.Name is not null && !string.Equals(c.Name, spec.Name, System.StringComparison.Ordinal)) continue;
            if (spec.StyleHash is not null && !string.Equals(c.StyleHash, spec.StyleHash, System.StringComparison.Ordinal)) continue;
            b.Add(c);
        }
        return b.ToImmutable();
    }
}
