// AL7 — Asset Library v2 · Story-Fitness boost.
//
// Pure-static · stateless · reason-traced.  Reads a frozen
// <see cref="FitnessSnapshot"/> and applies a deterministic +N
// promotion to the score of a Hit or DegradedHit.
//
// Boost mapping (charter rule #4 — determinism):
//     boost = (int)Math.Round(fitness · MaxBoost)
//     MaxBoost = 20
//
// Promotion policy (mirrors AL5 ClipCosineFinder.Promote semantics):
//   • Hit              → score + boost (clamped to 100), stays Hit.
//   • DegradedHit, in-leaf (AscendDistance == 0):
//       newScore ≥ HitThreshold → promote to Hit.
//       else                    → DegradedHit with boosted score.
//   • DegradedHit, cross-leaf (AscendDistance > 0):
//       boosted score, stays DegradedHit (never auto-promote across
//       a family-climb — that would be a silent fallback).
//   • GenerationRequired / HardBlocked → pass-through (boost cannot
//     conjure a candidate that the searcher rejected).
//
// Reason-trace asset.fitness.boost echoed in every Reason.

using System;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Fitness;

public static class StoryFitnessBoost
{
    public const string Ns = "asset.fitness.boost";

    /// <summary>Maximum +N boost a perfect (fitness=1.0) record can deliver.</summary>
    public const int MaxBoost = 20;

    /// <summary>
    /// Apply the (storyId, nativity, mood) fitness lookup to <paramref name="prior"/>.
    /// </summary>
    /// <param name="prior">Verdict from <see cref="AssetSearcher"/>.</param>
    /// <param name="snapshot">Frozen fitness snapshot from
    /// <see cref="StoryFitnessAggregator.Fold"/>.</param>
    /// <param name="storyId">Story scope key (must match writer's StoryId).</param>
    /// <param name="nativity">Nativity scope key (caller decides; usually
    /// <see cref="AssetSearchSpec.Bcp47"/> or the family path).</param>
    /// <param name="mood">Mood scope key (lowercase-snake taxonomy).</param>
    public static AssetSearchVerdict Promote(
        AssetSearchVerdict prior,
        FitnessSnapshot snapshot,
        string storyId,
        string nativity,
        string mood)
    {
        if (prior is null) throw new ArgumentNullException(nameof(prior));
        if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
        if (string.IsNullOrWhiteSpace(storyId)) throw new ArgumentException($"{Ns}: storyId empty.", nameof(storyId));
        if (string.IsNullOrWhiteSpace(nativity)) throw new ArgumentException($"{Ns}: nativity empty.", nameof(nativity));
        if (string.IsNullOrWhiteSpace(mood)) throw new ArgumentException($"{Ns}: mood empty.", nameof(mood));

        switch (prior)
        {
            case AssetSearchVerdict.Hit hit:
            {
                var (boost, fitness, n) = LookupBoost(snapshot, hit.Candidate.AssetId, storyId, nativity, mood);
                if (boost == 0)
                    return new AssetSearchVerdict.Hit(
                        hit.Candidate, hit.Score,
                        $"{prior.Reason} | {Ns}: no fitness data (storyId={storyId}, mood={mood}) — pass-through");

                var newScore = Clamp(hit.Score + boost);
                return new AssetSearchVerdict.Hit(
                    hit.Candidate, newScore,
                    $"{prior.Reason} | {Ns}: +{boost} (fitness={fitness:0.###}, n={n}) → score {hit.Score}→{newScore}");
            }

            case AssetSearchVerdict.DegradedHit deg:
            {
                var (boost, fitness, n) = LookupBoost(snapshot, deg.Candidate.AssetId, storyId, nativity, mood);
                if (boost == 0)
                    return new AssetSearchVerdict.DegradedHit(
                        deg.Candidate, deg.Score, deg.AscendDistance,
                        $"{prior.Reason} | {Ns}: no fitness data (storyId={storyId}, mood={mood}) — pass-through");

                var newScore = Clamp(deg.Score + boost);

                // Promote only when in-leaf AND newScore ≥ HitThreshold.
                if (deg.AscendDistance == 0 && newScore >= CulturalCueRanker.HitThreshold)
                {
                    return new AssetSearchVerdict.Hit(
                        deg.Candidate, newScore,
                        $"{prior.Reason} | {Ns}: +{boost} (fitness={fitness:0.###}, n={n}) → score {deg.Score}→{newScore} (promoted DegradedHit→Hit)");
                }

                return new AssetSearchVerdict.DegradedHit(
                    deg.Candidate, newScore, deg.AscendDistance,
                    $"{prior.Reason} | {Ns}: +{boost} (fitness={fitness:0.###}, n={n}) → score {deg.Score}→{newScore}");
            }

            case AssetSearchVerdict.GenerationRequired:
            case AssetSearchVerdict.HardBlocked:
                return prior;

            default:
                return prior;
        }
    }

    private static (int Boost, double Fitness, int N) LookupBoost(
        FitnessSnapshot snapshot, Guid assetId, string storyId, string nativity, string mood)
    {
        var key = new FitnessKey(assetId, storyId, nativity, mood);
        if (!snapshot.Entries.TryGetValue(key, out var entry))
            return (0, 0.0, 0);

        var f = entry.Fitness;
        if (double.IsNaN(f) || f <= 0.0) return (0, f, entry.SampleCount);
        if (f > 1.0) f = 1.0;
        var boost = (int)Math.Round(f * MaxBoost, MidpointRounding.AwayFromZero);
        return (boost, f, entry.SampleCount);
    }

    private static int Clamp(int score) => score < 0 ? 0 : (score > 100 ? 100 : score);
}
