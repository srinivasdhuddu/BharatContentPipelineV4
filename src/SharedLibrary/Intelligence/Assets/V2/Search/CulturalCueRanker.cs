// AL4 — CulturalCueRanker.
//
// 3-rule pipeline (locked):
//   1. Hard-block — any candidate cue ∈ spec.HardBlockedCues → eliminate.
//   2. Family-climb honour — caller of the ranker has already constrained the
//      candidate pool to the family slice; the ranker is told the climb depth
//      so it can apply the per-step penalty deterministically.
//   3. Cue-affinity — score = base − 10·ascendDistance + min(40, 10·matched).
//      Where base = 60 if RequiredCues is empty (any in-leaf candidate is a
//      base-60 floor); else 60 + bonus per matched cue (cap +40 at 4 matches).
//      No required cues + no candidate cues → 60 (neutral).
//
// Pure-static · stateless · reason-traced.  Ns="asset.search.cue".

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Intelligence.Assets.V2.Search;

/// <summary>
/// Pure-static ranker.  Reason-trace Ns="asset.search.cue".
/// </summary>
public static class CulturalCueRanker
{
    /// <summary>Reason-trace namespace echoed in every <see cref="ScoreOne"/> verdict.</summary>
    public const string Ns = "asset.search.cue";

    /// <summary>Minimum score for the <c>Hit</c> verdict; below this is <c>DegradedHit</c>.</summary>
    public const int HitThreshold = 60;

    /// <summary>Per-ancestor-step penalty applied by family climb.</summary>
    public const int AscendStepPenalty = 10;

    /// <summary>Per-cue-match bonus (capped at 4 matches → +40).</summary>
    public const int CueMatchBonus = 10;

    /// <summary>Maximum total cue bonus (4 cues × 10).</summary>
    public const int MaxCueBonus = 40;

    /// <summary>One scored candidate.  Sealed record · primary-ctor only.</summary>
    public sealed record ScoredCandidate(
        AssetCandidate Candidate,
        int Score,
        int AscendDistance,
        int MatchedCueCount,
        bool HardBlocked,
        string Reason);

    /// <summary>
    /// Score one candidate against a spec under a known ascend distance.
    /// Hard-block check is the first thing — never returns a non-blocked verdict
    /// for a candidate carrying any blocked cue.
    /// </summary>
    public static ScoredCandidate ScoreOne(
        AssetCandidate candidate,
        AssetSearchSpec spec,
        int ascendDistance)
    {
        if (ascendDistance < 0)
            ascendDistance = 0;

        // Rule 1 — hard-block.
        if (!spec.HardBlockedCues.IsDefaultOrEmpty)
        {
            foreach (var blocked in spec.HardBlockedCues)
            {
                if (candidate.CulturalCues.Contains(blocked))
                    return new ScoredCandidate(
                        candidate,
                        Score: 0,
                        AscendDistance: ascendDistance,
                        MatchedCueCount: 0,
                        HardBlocked: true,
                        Reason: $"{Ns}: hard-block on cue '{blocked}'");
            }
        }

        // Rule 2 + 3 — family penalty + cue affinity.
        int matched = 0;
        if (!spec.RequiredCues.IsDefaultOrEmpty)
        {
            foreach (var req in spec.RequiredCues)
            {
                if (candidate.CulturalCues.Contains(req))
                    matched++;
            }
        }

        int bonus = System.Math.Min(MaxCueBonus, matched * CueMatchBonus);
        int penalty = ascendDistance * AscendStepPenalty;
        int score = HitThreshold + bonus - penalty;
        if (score < 0) score = 0;

        return new ScoredCandidate(
            candidate,
            Score: score,
            AscendDistance: ascendDistance,
            MatchedCueCount: matched,
            HardBlocked: false,
            Reason: $"{Ns}: score={score} (base={HitThreshold}, bonus={bonus}, penalty={penalty}, matched={matched})");
    }

    /// <summary>
    /// Allocation-light score core for hot paths (<see cref="AssetSearcher"/>).
    /// Returns (matched, hardBlockedCue) so the caller can build the reason
    /// once for the winning row only.  Negative <paramref name="ascendDistance"/>
    /// is coerced to 0 by the caller (we trust it here).
    /// </summary>
    public static (int Score, int Matched, string? BlockedCue) ScoreCore(
        AssetCandidate candidate,
        AssetSearchSpec spec,
        int ascendDistance)
    {
        if (!spec.HardBlockedCues.IsDefaultOrEmpty)
        {
            for (int i = 0; i < spec.HardBlockedCues.Length; i++)
            {
                var blocked = spec.HardBlockedCues[i];
                if (candidate.CulturalCues.Contains(blocked))
                    return (0, 0, blocked);
            }
        }

        int matched = 0;
        if (!spec.RequiredCues.IsDefaultOrEmpty)
        {
            for (int i = 0; i < spec.RequiredCues.Length; i++)
            {
                if (candidate.CulturalCues.Contains(spec.RequiredCues[i]))
                    matched++;
            }
        }

        int bonus = System.Math.Min(MaxCueBonus, matched * CueMatchBonus);
        int penalty = ascendDistance * AscendStepPenalty;
        int score = HitThreshold + bonus - penalty;
        if (score < 0) score = 0;
        return (score, matched, null);
    }

    /// <summary>
    /// Score a slice of candidates already pre-filtered to one ancestor depth.
    /// Returns scored rows in deterministic order: score DESC, then AssetId ASC.
    /// </summary>
    public static ImmutableArray<ScoredCandidate> ScoreSlice(
        IReadOnlyList<AssetCandidate> candidates,
        AssetSearchSpec spec,
        int ascendDistance)
    {
        if (candidates is null || candidates.Count == 0)
            return ImmutableArray<ScoredCandidate>.Empty;

        var b = ImmutableArray.CreateBuilder<ScoredCandidate>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
            b.Add(ScoreOne(candidates[i], spec, ascendDistance));

        return b.ToImmutable()
                .Sort((a, c) =>
                {
                    int s = c.Score.CompareTo(a.Score);
                    if (s != 0) return s;
                    return a.Candidate.AssetId.CompareTo(c.Candidate.AssetId);
                });
    }
}
