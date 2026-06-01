// AL4 — AssetSearcher composer.
//
// Pure-static composition of the three primitives:
//   1. ExactNativityFinder.Find — ascend distance 0.
//   2. CulturalCueRanker.ScoreSlice on the leaf bucket.
//   3. If best non-blocked score ≥ HitThreshold AND no leaf cue hard-block → Hit.
//   4. Else FamilyClimbFinder.Climb → walk leaf-out buckets until first
//      non-empty + non-all-blocked bucket; return DegradedHit of the top score.
//   5. Else if every survivor was hard-blocked at every level → HardBlocked.
//   6. Else GenerationRequired.
//
// Reason-trace Ns="asset.search.compose".  Pure · stateless · deterministic
// (tie-break uses AssetId ASC inside CulturalCueRanker).

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Intelligence.Assets.V2.Clip;

namespace SharedLibrary.Intelligence.Assets.V2.Search;

/// <summary>Pure-static composer of the AL4 finder + ranker pipeline.</summary>
public static class AssetSearcher
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.search.compose";

    /// <summary>
    /// AL5 — full 4-verdict search composed with CLIP-cosine promote-only
    /// post-pass.  Equivalent to <see cref="Search"/> when the result is
    /// anything other than DegradedHit with score &lt; 60; otherwise the
    /// CLIP finder gets a chance to STRICTLY promote the verdict.
    /// CLIP can never demote.
    /// </summary>
    public static AssetSearchVerdict SearchWithClip(
        IAssetCandidateSource source,
        IClipEmbedder embedder,
        IClipEmbeddingStore store,
        AssetSearchSpec spec)
    {
        var prior = Search(source, spec);
        return ClipCosineFinder.Promote(prior, source, embedder, store, spec);
    }

    /// <summary>
    /// Run the full 4-verdict search.  Hot path: walks ancestors leaf-out and
    /// uses <see cref="IAssetCandidateSource.ListByKindAndBcp47"/> per sibling
    /// leaf (production indexes give O(1) per call).
    /// </summary>
    public static AssetSearchVerdict Search(
        IAssetCandidateSource source,
        AssetSearchSpec spec)
    {
        if (source is null)
            throw new System.ArgumentNullException(nameof(source));

        var blockedIds = ImmutableArray.CreateBuilder<System.Guid>();

        // Stage 1 — exact-nativity (ascend = 0).
        var leafBucket = NameStyleFilter(source.ListByKindAndBcp47(spec.Kind, spec.Bcp47), spec);
        if (leafBucket.Length > 0)
        {
            var (verdict, blockedHere) = TryPromote(leafBucket, spec, ascendDistance: 0);
            blockedIds.AddRange(blockedHere);
            if (verdict is not null)
                return verdict;
        }

        // Stage 2 — family-climb.  Walk ancestors leaf → root (skip leaf, already done).
        // Inline-argmax across all sibling leaves to avoid per-bucket builder allocation.
        var ancestors = NativityFamily.NativityFamilyTree.AncestorsOf(spec.Bcp47);
        ImmutableArray<System.Guid>.Builder? climbBlocked = null;
        for (int idx = ancestors.Length - 2; idx >= 0; idx--)
        {
            var ancestor = ancestors[idx];
            int ascend = (ancestors.Length - 1) - idx;

            var leavesUnder = NativityFamily.NativityFamilyTree.LeavesUnder(ancestor);
            AssetCandidate? bestCand = null;
            int bestScore = -1;
            int bestMatched = 0;
            int bucketCount = 0;

            for (int j = 0; j < leavesUnder.Length; j++)
            {
                var leaf = leavesUnder[j];
                if (string.Equals(leaf, spec.Bcp47, System.StringComparison.Ordinal))
                    continue; // exact leaf is ascend-0 only.
                var rows = source.ListByKindAndBcp47(spec.Kind, leaf);
                for (int k = 0; k < rows.Length; k++)
                {
                    var c = rows[k];
                    if (spec.Name is not null && !string.Equals(c.Name, spec.Name, System.StringComparison.Ordinal)) continue;
                    if (spec.StyleHash is not null && !string.Equals(c.StyleHash, spec.StyleHash, System.StringComparison.Ordinal)) continue;
                    bucketCount++;
                    var (score, matched, blockedCue) = CulturalCueRanker.ScoreCore(c, spec, ascend);
                    if (blockedCue is not null)
                    {
                        climbBlocked ??= ImmutableArray.CreateBuilder<System.Guid>();
                        climbBlocked.Add(c.AssetId);
                        continue;
                    }
                    if (bestCand is null
                        || score > bestScore
                        || (score == bestScore && c.AssetId.CompareTo(bestCand.AssetId) < 0))
                    {
                        bestCand = c;
                        bestScore = score;
                        bestMatched = matched;
                    }
                }
            }

            if (bucketCount == 0) continue;
            if (bestCand is null) continue; // all blocked at this depth — keep climbing.

            return new AssetSearchVerdict.DegradedHit(
                Candidate: bestCand,
                Score: bestScore,
                AscendDistance: ascend,
                Reason: $"{Ns}: family-climb {ascend} step(s), score={bestScore}, matched={bestMatched}");
        }

        // Stage 3 — terminal disposition.  Combine stage-1 + stage-2 hard blocks.
        var stage1Blocked = blockedIds.ToImmutable();
        if (climbBlocked is not null)
        {
            var combined = stage1Blocked.AddRange(climbBlocked.ToImmutable());
            var dedup = combined.Distinct().ToImmutableArray();
            return new AssetSearchVerdict.HardBlocked(
                BlockedAssetIds: dedup,
                Reason: $"{Ns}: all {dedup.Length} candidates eliminated by hard-block cue");
        }
        if (stage1Blocked.Length > 0)
        {
            var dedup = stage1Blocked.Distinct().ToImmutableArray();
            return new AssetSearchVerdict.HardBlocked(
                BlockedAssetIds: dedup,
                Reason: $"{Ns}: all {dedup.Length} candidates eliminated by hard-block cue");
        }

        return new AssetSearchVerdict.GenerationRequired(
            Spec: new GenerationSpec(spec.Kind, spec.Bcp47, spec.Name, spec.StyleHash, spec.RequiredCues),
            Reason: $"{Ns}: no candidate found at any ancestor depth");
    }

    /// <summary>Apply Name/StyleHash filters to a leaf bucket (Kind+Bcp47 already matched).</summary>
    private static ImmutableArray<AssetCandidate> NameStyleFilter(
        ImmutableArray<AssetCandidate> rows,
        AssetSearchSpec spec)
    {
        if (rows.IsDefaultOrEmpty) return ImmutableArray<AssetCandidate>.Empty;
        if (spec.Name is null && spec.StyleHash is null) return rows;
        var b = ImmutableArray.CreateBuilder<AssetCandidate>();
        for (int i = 0; i < rows.Length; i++)
        {
            var c = rows[i];
            if (spec.Name is not null && !string.Equals(c.Name, spec.Name, System.StringComparison.Ordinal)) continue;
            if (spec.StyleHash is not null && !string.Equals(c.StyleHash, spec.StyleHash, System.StringComparison.Ordinal)) continue;
            b.Add(c);
        }
        return b.ToImmutable();
    }

    /// <summary>
    /// Variant that takes a pre-fetched pool (used by the perf gate to avoid
    /// per-call source dispatch).  Behaviour identical to <see cref="Search"/>.
    /// </summary>
    public static AssetSearchVerdict SearchWithPool(
        IReadOnlyList<AssetCandidate> pool,
        AssetSearchSpec spec)
    {
        var blockedIds = ImmutableArray.CreateBuilder<System.Guid>();

        // Stage 1 — exact-nativity slice.
        var exact = ExactNativityFinder.Find(pool, spec);
        if (exact.Length > 0)
        {
            var (verdict, blockedHere) = TryPromote(exact, spec, ascendDistance: 0);
            blockedIds.AddRange(blockedHere);
            if (verdict is not null)
                return verdict;
        }

        // Stage 2 — family-climb buckets (already exclude exact leaf when ascend>0).
        var climb = FamilyClimbFinder.Climb(pool, spec);
        for (int i = 0; i < climb.Length; i++)
        {
            var bucket = climb[i];
            var (verdict, blockedHere) = TryPromote(bucket.Candidates, spec, bucket.AscendDistance);
            blockedIds.AddRange(blockedHere);
            if (verdict is not null)
                return verdict;
        }

        // Stage 3 — terminal disposition.
        var blocked = blockedIds.ToImmutable();
        if (blocked.Length > 0)
        {
            // Dedupe — a hard-blocked candidate may appear in every ancestor bucket.
            var dedup = blocked.Distinct().ToImmutableArray();
            // We saw candidates; they all hard-blocked.  Refuse generation.
            return new AssetSearchVerdict.HardBlocked(
                BlockedAssetIds: dedup,
                Reason: $"{Ns}: all {dedup.Length} candidates eliminated by hard-block cue");
        }

        return new AssetSearchVerdict.GenerationRequired(
            Spec: new GenerationSpec(spec.Kind, spec.Bcp47, spec.Name, spec.StyleHash, spec.RequiredCues),
            Reason: $"{Ns}: no candidate found at any ancestor depth");
    }

    /// <summary>
    /// Try to promote a slice to Hit / DegradedHit.  Single-pass argmax
    /// using <see cref="CulturalCueRanker.ScoreCore"/> (no per-row allocations).
    /// Tie-break: score DESC, AssetId ASC.  Returns (verdict, hardBlockedIds).
    /// </summary>
    private static (AssetSearchVerdict? Verdict, ImmutableArray<System.Guid> HardBlocked) TryPromote(
        ImmutableArray<AssetCandidate> bucket,
        AssetSearchSpec spec,
        int ascendDistance)
    {
        if (bucket.IsDefaultOrEmpty)
            return (null, ImmutableArray<System.Guid>.Empty);

        if (ascendDistance < 0) ascendDistance = 0;

        ImmutableArray<System.Guid>.Builder? blockedHere = null;
        AssetCandidate? bestCandidate = null;
        int bestScore = -1;
        int bestMatched = 0;
        for (int i = 0; i < bucket.Length; i++)
        {
            var c = bucket[i];
            var (score, matched, blockedCue) = CulturalCueRanker.ScoreCore(c, spec, ascendDistance);
            if (blockedCue is not null)
            {
                blockedHere ??= ImmutableArray.CreateBuilder<System.Guid>();
                blockedHere.Add(c.AssetId);
                continue;
            }
            if (bestCandidate is null
                || score > bestScore
                || (score == bestScore && c.AssetId.CompareTo(bestCandidate.AssetId) < 0))
            {
                bestCandidate = c;
                bestScore = score;
                bestMatched = matched;
            }
        }

        var blockedOut = blockedHere?.ToImmutable() ?? ImmutableArray<System.Guid>.Empty;

        if (bestCandidate is null)
            return (null, blockedOut);

        if (ascendDistance == 0 && bestScore >= CulturalCueRanker.HitThreshold)
        {
            return (new AssetSearchVerdict.Hit(
                Candidate: bestCandidate,
                Score: bestScore,
                Reason: $"{Ns}: exact-nativity hit, score={bestScore}, matched={bestMatched}"),
                blockedOut);
        }

        return (new AssetSearchVerdict.DegradedHit(
            Candidate: bestCandidate,
            Score: bestScore,
            AscendDistance: ascendDistance,
            Reason: ascendDistance == 0
                ? $"{Ns}: in-leaf degraded, score={bestScore}, matched={bestMatched}"
                : $"{Ns}: family-climb {ascendDistance} step(s), score={bestScore}, matched={bestMatched}"),
            blockedOut);
    }

    /// <summary>
    /// Trivial in-memory <see cref="IAssetCandidateSource"/> for tests + perf bench.
    /// Pre-buckets candidates by Kind and by (Kind, Bcp47) once.
    /// </summary>
    public sealed class InMemoryCandidateSource : IAssetCandidateSource
    {
        private readonly ImmutableDictionary<AssetKind3D, ImmutableArray<AssetCandidate>> _byKind;
        private readonly ImmutableDictionary<(AssetKind3D, string), ImmutableArray<AssetCandidate>> _byKindBcp47;

        public InMemoryCandidateSource(IEnumerable<AssetCandidate> candidates)
        {
            if (candidates is null) throw new System.ArgumentNullException(nameof(candidates));
            var materialised = candidates as IReadOnlyList<AssetCandidate> ?? candidates.ToArray();
            _byKind = materialised
                .GroupBy(c => c.Kind)
                .ToImmutableDictionary(
                    g => g.Key,
                    g => g.ToImmutableArray());
            _byKindBcp47 = materialised
                .GroupBy(c => (c.Kind, c.Bcp47))
                .ToImmutableDictionary(
                    g => g.Key,
                    g => g.ToImmutableArray());
        }

        public ImmutableArray<AssetCandidate> ListByKind(AssetKind3D kind) =>
            _byKind.TryGetValue(kind, out var arr) ? arr : ImmutableArray<AssetCandidate>.Empty;

        public ImmutableArray<AssetCandidate> ListByKindAndBcp47(AssetKind3D kind, string bcp47) =>
            _byKindBcp47.TryGetValue((kind, bcp47), out var arr)
                ? arr
                : ImmutableArray<AssetCandidate>.Empty;
    }
}
