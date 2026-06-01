// AL5 — Asset Library v2 · ClipCosineFinder (promote-only).
//
// Contract (charter-locked):
//   • Runs ONLY when the prior verdict is a DegradedHit with Score < 60.
//     Hit / HardBlocked / GenerationRequired are returned unchanged.
//   • CLIP is allowed to PROMOTE the verdict; it can NEVER demote.
//     A candidate is only emitted if its derived clipScore strictly
//     exceeds the prior verdict's Score.
//   • Hard-block + Name + StyleHash filters from <see cref="AssetSearchSpec"/>
//     bind exactly as in AL4.  CLIP cannot bypass cultural hard-blocks.
//   • Cross-bcp47 promotions remain DegradedHit (ascend distance computed
//     from <c>NativityFamilyTree</c>); only same-leaf promotions can
//     become a Hit, and only when clipScore ≥ HitThreshold (60).
//
// Pure-static · stateless · reason-traced.  Sealed records, primary-ctor only.
// Ns="asset.search.clip".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Clip;

public static class ClipCosineFinder
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.search.clip";

    /// <summary>Score threshold above which an in-leaf result becomes a Hit.</summary>
    public const int HitThreshold = 60;

    /// <summary>
    /// Promote-only composition.  Returns either the prior verdict
    /// (always a valid choice) or a strictly better verdict derived
    /// from CLIP cosine over the candidate pool.
    /// </summary>
    /// <param name="prior">Prior verdict from the AL4 search composer.</param>
    /// <param name="source">Same source the AL4 search used.</param>
    /// <param name="embedder">Text embedder for the spec.</param>
    /// <param name="store">Per-asset embedding store (sha-keyed in production).</param>
    /// <param name="spec">Original search spec (filters bind here too).</param>
    public static AssetSearchVerdict Promote(
        AssetSearchVerdict prior,
        IAssetCandidateSource source,
        IClipEmbedder embedder,
        IClipEmbeddingStore store,
        AssetSearchSpec spec)
    {
        if (prior is null) throw new ArgumentNullException(nameof(prior));
        if (source is null) throw new ArgumentNullException(nameof(source));
        if (embedder is null) throw new ArgumentNullException(nameof(embedder));
        if (store is null) throw new ArgumentNullException(nameof(store));

        // Promote-only gate — only DegradedHit with Score<60 is eligible.
        if (prior is not AssetSearchVerdict.DegradedHit dh)
            return prior;
        if (dh.Score >= HitThreshold)
            return prior;

        // Pool: same Kind, all bcp47 leaves.  Filters applied below.
        var pool = source.ListByKind(spec.Kind);
        if (pool.IsDefaultOrEmpty)
            return prior;

        // Embed spec as text.  Stable canonical render — order-independent.
        var queryText = RenderSpec(spec);
        var queryVec = embedder.EmbedText(queryText).Vector;

        AssetCandidate? bestCand = null;
        double bestCos = double.NegativeInfinity;
        int evaluated = 0;
        int covered = 0;

        for (int i = 0; i < pool.Length; i++)
        {
            var c = pool[i];

            // Filter: name + style first (cheap).
            if (spec.Name is not null && !string.Equals(c.Name, spec.Name, StringComparison.Ordinal)) continue;
            if (spec.StyleHash is not null && !string.Equals(c.StyleHash, spec.StyleHash, StringComparison.Ordinal)) continue;

            // Filter: hard-block (charter — CLIP cannot bypass cultural hard-blocks).
            if (HasHardBlock(c, spec)) continue;

            evaluated++;

            var emb = store.TryGet(c.AssetId);
            if (emb is null) continue; // graceful — coverage gap, never throw.
            covered++;

            double cos = ClipMath.Cosine(queryVec, emb.Vector);
            if (cos > bestCos
                || (cos == bestCos
                    && bestCand is not null
                    && c.AssetId.CompareTo(bestCand.AssetId) < 0))
            {
                bestCos = cos;
                bestCand = c;
            }
        }

        if (bestCand is null)
            return prior; // no covered, non-blocked candidate.

        int clipScore = ScoreFromCosine(bestCos);

        // Promote-only — must be strictly better than prior.
        if (clipScore <= dh.Score)
            return prior;

        // Same leaf → can become a Hit if score ≥ 60.
        bool sameLeaf = string.Equals(bestCand.Bcp47, spec.Bcp47, StringComparison.Ordinal);
        if (sameLeaf && clipScore >= HitThreshold)
        {
            return new AssetSearchVerdict.Hit(
                Candidate: bestCand,
                Score: clipScore,
                Reason: $"{Ns}: clip-promoted hit, cos={bestCos:F3}, score={clipScore}, evaluated={evaluated}, covered={covered}");
        }

        // Cross-leaf or below threshold → DegradedHit with computed ascend.
        int ascend = sameLeaf ? 0 : AscendDistance(spec.Bcp47, bestCand.Bcp47);

        return new AssetSearchVerdict.DegradedHit(
            Candidate: bestCand,
            Score: clipScore,
            AscendDistance: ascend,
            Reason: $"{Ns}: clip-promoted degraded, cos={bestCos:F3}, score={clipScore}, ascend={ascend}, evaluated={evaluated}, covered={covered}");
    }

    /// <summary>
    /// Map cosine ∈ [-1, 1] to an integer score ∈ [0, 100].  Negative
    /// cosines clamp to 0 (CLIP can't promote on opposing semantics).
    /// </summary>
    public static int ScoreFromCosine(double cosine)
    {
        if (double.IsNaN(cosine) || cosine <= 0d) return 0;
        if (cosine >= 1d) return 100;
        return (int)Math.Round(cosine * 100d);
    }

    /// <summary>
    /// Stable canonical rendering of a spec into text for embedding.
    /// Cue ordering is sorted to keep the query reproducible across calls.
    /// </summary>
    public static string RenderSpec(AssetSearchSpec spec)
    {
        var cues = spec.RequiredCues.IsDefaultOrEmpty
            ? Array.Empty<string>()
            : spec.RequiredCues.ToArray();
        Array.Sort(cues, StringComparer.Ordinal);
        var name = spec.Name ?? "*";
        var style = spec.StyleHash ?? "*";
        return $"kind={spec.Kind} bcp47={spec.Bcp47} name={name} style={style} cues=[{string.Join(",", cues)}]";
    }

    /// <summary>Does this candidate carry any hard-blocked cue?</summary>
    private static bool HasHardBlock(AssetCandidate c, AssetSearchSpec spec)
    {
        if (spec.HardBlockedCues.IsDefaultOrEmpty) return false;
        for (int i = 0; i < spec.HardBlockedCues.Length; i++)
        {
            if (c.CulturalCues.Contains(spec.HardBlockedCues[i])) return true;
        }
        return false;
    }

    /// <summary>
    /// Family-tree ascend distance between two leaves.  Walks ancestors of
    /// <paramref name="specBcp47"/> leaf→root; first ancestor whose
    /// <c>LeavesUnder</c> contains <paramref name="candBcp47"/> wins.
    /// Returns <see cref="int.MaxValue"/> if the leaves share no ancestor
    /// (should never happen for known BCP-47s — universal is shared root).
    /// </summary>
    public static int AscendDistance(string specBcp47, string candBcp47)
    {
        if (string.Equals(specBcp47, candBcp47, StringComparison.Ordinal)) return 0;
        var ancestors = NativityFamilyTree.AncestorsOf(specBcp47);
        if (ancestors.IsDefaultOrEmpty) return int.MaxValue;
        // ancestors[^1] = leaf; walk leaf-out (reverse).
        for (int idx = ancestors.Length - 2; idx >= 0; idx--)
        {
            int ascend = (ancestors.Length - 1) - idx;
            var leaves = NativityFamilyTree.LeavesUnder(ancestors[idx]);
            for (int j = 0; j < leaves.Length; j++)
            {
                if (string.Equals(leaves[j], candBcp47, StringComparison.Ordinal))
                    return ascend;
            }
        }
        return int.MaxValue;
    }
}
