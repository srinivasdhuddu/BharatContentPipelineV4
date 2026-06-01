// AL4 — FamilyClimbFinder.
//
// Stage-2 finder.  When ExactNativityFinder returns 0 survivors (or all are
// hard-blocked), walk the NativityFamilyTree from spec.Bcp47 toward the root
// and collect candidates whose family path is rooted at the current ancestor.
//
// Result is a list of (AscendDistance, Candidate) where AscendDistance = 0 is
// the leaf itself, 1 is parent, etc.  Closer ancestors come first so the
// composer can stop early on the first non-empty bucket.
//
// Pure-static · stateless · reason-traced.  Ns="asset.search.family".

using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;

namespace SharedLibrary.Intelligence.Assets.V2.Search;

/// <summary>One bucket of family-climb candidates at a known ascend distance.</summary>
public sealed record FamilyClimbBucket(
    int AscendDistance,
    string AncestorPath,
    ImmutableArray<AssetCandidate> Candidates);

/// <summary>
/// Pure-static family-climb finder.
/// </summary>
public static class FamilyClimbFinder
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.search.family";

    /// <summary>
    /// Walk ancestors leaf → root.  Each bucket holds candidates whose
    /// NativityFamilyPath starts at the current ancestor (or equals it).
    /// Earlier buckets are closer to the leaf (lower AscendDistance).
    /// Empty buckets are ELIDED (not emitted).
    /// </summary>
    public static ImmutableArray<FamilyClimbBucket> Climb(
        IReadOnlyList<AssetCandidate> pool,
        AssetSearchSpec spec)
    {
        if (pool is null || pool.Count == 0)
            return ImmutableArray<FamilyClimbBucket>.Empty;
        if (!NativityFamilyTree.IsKnownBcp47(spec.Bcp47))
            return ImmutableArray<FamilyClimbBucket>.Empty;

        // Ancestors come root → leaf; we want leaf → root, so reverse.
        var rootToLeaf = NativityFamilyTree.AncestorsOf(spec.Bcp47);
        var buckets = ImmutableArray.CreateBuilder<FamilyClimbBucket>(rootToLeaf.Length);

        // ascendDistance: 0 = leaf, max = root.
        // rootToLeaf[^1] = leaf, rootToLeaf[0] = root.
        for (int idx = rootToLeaf.Length - 1; idx >= 0; idx--)
        {
            var ancestor = rootToLeaf[idx];
            int ascend = (rootToLeaf.Length - 1) - idx;

            var inBucket = ImmutableArray.CreateBuilder<AssetCandidate>();
            for (int i = 0; i < pool.Count; i++)
            {
                var c = pool[i];
                if (c.Kind != spec.Kind) continue;

                if (!FamilyMatch(c.NativityFamilyPath, ancestor))
                    continue;

                if (spec.Name is not null && !string.Equals(c.Name, spec.Name, System.StringComparison.Ordinal))
                    continue;
                if (spec.StyleHash is not null && !string.Equals(c.StyleHash, spec.StyleHash, System.StringComparison.Ordinal))
                    continue;

                // Exclude exact-leaf when ascend > 0 — they belong to ascend=0 bucket only.
                if (ascend > 0 && string.Equals(c.Bcp47, spec.Bcp47, System.StringComparison.Ordinal))
                    continue;

                inBucket.Add(c);
            }

            if (inBucket.Count > 0)
                buckets.Add(new FamilyClimbBucket(ascend, ancestor, inBucket.ToImmutable()));
        }

        return buckets.ToImmutable();
    }

    /// <summary>True iff <paramref name="candidatePath"/> equals or is rooted at <paramref name="ancestor"/>.</summary>
    private static bool FamilyMatch(string candidatePath, string ancestor)
    {
        if (string.IsNullOrEmpty(candidatePath) || string.IsNullOrEmpty(ancestor))
            return false;
        if (string.Equals(candidatePath, ancestor, System.StringComparison.Ordinal))
            return true;
        var prefix = ancestor + NativityFamilyTree.Separator;
        return candidatePath.StartsWith(prefix, System.StringComparison.Ordinal);
    }
}
