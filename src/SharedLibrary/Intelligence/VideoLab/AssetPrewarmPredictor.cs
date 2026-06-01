// VL.cog.assets.prewarm — Innovation 5.3: asset prewarm predictor.
//
// The rendering tier has an asset cache (3D models, character meshes,
// background images, voice clips). Cold-cache fetches add 5–30s
// latency to the first frame of a render. If we can predict which
// ingredients are likely needed in the next N hours, we can pre-warm
// the cache during off-peak windows and the renders start instantly.
//
// 5.3 fuses three pure signals:
//
//   1. DIRECTLY QUEUED — ingredient is referenced by a pending job
//      already on the queue. Score = 1.0; this is certain.
//
//   2. CO-OCCURRENCE — for each pending job, find ingredients that
//      historically appeared in the SAME job as any of the pending
//      job's ingredients. Co-occurring ingredients tend to be
//      bundled (e.g. Vishnu + Lakshmi in mythological renders, or
//      news_intro_clip + news_outro_clip in NewsExplainer renders).
//
//   3. RECENCY — ingredients used recently are more likely to be
//      used again soon than ingredients last seen 30 days ago.
//
// Final score = w_co × coFrac + w_rec × recFrac (clamped to [0, 1]),
// or 1.0 if the ingredient is directly queued.
//
// Locked properties:
//
//   1. PURE — same history + pending + clock + policy → same report.
//   2. NO I/O, NO DI, NO DB — a pure analytical planner.
//   3. DIRECTLY QUEUED always scores 1.0 — strongest possible signal.
//   4. MinHistoricalAppearances gates noise — singletons aren't
//      candidates unless they're directly queued.
//   5. Recency window filters out stale-only ingredients.
//   6. DETERMINISTIC ranking: score desc, ties → IngredientId asc.
//   7. Score clamped to [0, 1] regardless of weight policy.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One historical (ingredient × job × time) usage record.</summary>
public sealed record IngredientUsageEntry(
    string IngredientId,
    Guid JobId,
    DateTimeOffset UsedAtUtc);

/// <summary>Edge in the bipartite (pending-job × ingredient) graph for the next window.</summary>
public sealed record PendingJobIngredientLink(
    Guid JobId,
    string IngredientId);

/// <summary>One pre-warm recommendation row.</summary>
public sealed record AssetPrewarmRecommendation(
    string IngredientId,
    double Score,
    bool DirectlyQueued,
    int RecencyCount,
    int CoOccurrenceJobCount,
    string Reason);

/// <summary>Tunable policy.</summary>
public sealed record AssetPrewarmPolicy(
    /// <summary>Window for the "recency" signal. Default 7 days.</summary>
    TimeSpan? RecencyWindow = null,
    /// <summary>Max recommendations returned. Default 50.</summary>
    int MaxRecommendations = 50,
    /// <summary>Weight on the co-occurrence signal. Default 0.6.</summary>
    double CoOccurrenceWeight = 0.6,
    /// <summary>Weight on the recency signal. Default 0.4.</summary>
    double RecencyWeight = 0.4,
    /// <summary>Minimum historical appearances to be a non-direct candidate. Default 2.</summary>
    int MinHistoricalAppearances = 2);

/// <summary>Final report.</summary>
public sealed record AssetPrewarmReport(
    int CandidatesConsidered,
    int RecommendationCount,
    IReadOnlyList<AssetPrewarmRecommendation> Recommendations,
    string Reason)
{
    public static AssetPrewarmReport Empty(string reason) => new(
        CandidatesConsidered: 0,
        RecommendationCount:  0,
        Recommendations:      Array.Empty<AssetPrewarmRecommendation>(),
        Reason:               reason);
}

/// <summary>Pure 3-signal asset-cache pre-warming predictor.</summary>
public static class AssetPrewarmPredictor
{
    public static AssetPrewarmReport Predict(
        IEnumerable<IngredientUsageEntry> history,
        IEnumerable<PendingJobIngredientLink> pending,
        DateTimeOffset nowUtc,
        AssetPrewarmPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(pending);
        var p = policy ?? new AssetPrewarmPolicy();
        if (p.RecencyWindow.HasValue && p.RecencyWindow.Value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(policy), "RecencyWindow must be > 0.");
        if (p.MaxRecommendations < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "MaxRecommendations must be ≥ 1.");
        if (p.CoOccurrenceWeight < 0 || p.RecencyWeight < 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "Weights must be ≥ 0.");
        if (p.MinHistoricalAppearances < 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "MinHistoricalAppearances must be ≥ 1.");

        var window = p.RecencyWindow ?? TimeSpan.FromDays(7);
        var historyList = history
            .Where(h => h is not null && !string.IsNullOrWhiteSpace(h.IngredientId))
            .ToList();
        var pendingList = pending
            .Where(l => l is not null && !string.IsNullOrWhiteSpace(l.IngredientId))
            .ToList();

        if (historyList.Count == 0 && pendingList.Count == 0)
            return AssetPrewarmReport.Empty("Empty history and pending queue — nothing to pre-warm.");

        // Recency window filter
        var recentHistory = historyList
            .Where(h => nowUtc - h.UsedAtUtc <= window && nowUtc - h.UsedAtUtc >= TimeSpan.Zero)
            .ToList();

        // Recency counts per ingredient
        var recencyCounts = recentHistory
            .GroupBy(h => h.IngredientId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        // Build job → ingredient-set map across ALL history (not just recent — co-occurrence is a longer-window signal)
        var jobIngredients = historyList
            .GroupBy(h => h.JobId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlySet<string>)new HashSet<string>(g.Select(x => x.IngredientId), StringComparer.Ordinal));

        // Build ingredient → set-of-cohabitants in any historical job
        var cohabitants = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var bag in jobIngredients.Values)
        {
            foreach (var i in bag)
            {
                if (!cohabitants.TryGetValue(i, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    cohabitants[i] = set;
                }
                foreach (var j in bag)
                    if (!StringComparer.Ordinal.Equals(i, j))
                        set.Add(j);
            }
        }

        // Pending → ingredient sets per job
        var pendingByJob = pendingList
            .GroupBy(l => l.JobId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlySet<string>)new HashSet<string>(g.Select(x => x.IngredientId), StringComparer.Ordinal));
        var directlyQueued = new HashSet<string>(
            pendingList.Select(l => l.IngredientId),
            StringComparer.Ordinal);

        // Candidate set:
        //   • every directly-queued ingredient (regardless of history)
        //   • every history-window ingredient with ≥ MinHistoricalAppearances appearances
        var candidates = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var id in directlyQueued) candidates.Add(id);
        foreach (var (id, count) in recencyCounts)
            if (count >= p.MinHistoricalAppearances) candidates.Add(id);

        if (candidates.Count == 0)
            return AssetPrewarmReport.Empty("No candidates cleared the recency-window threshold.");

        // For score normalisation, max recency among non-directly-queued candidates
        var maxRecencyAmongCandidates = candidates
            .Where(c => !directlyQueued.Contains(c))
            .Select(c => recencyCounts.TryGetValue(c, out var v) ? v : 0)
            .DefaultIfEmpty(0)
            .Max();

        var totalPendingJobs = Math.Max(pendingByJob.Count, 1);

        var recs = new List<AssetPrewarmRecommendation>(candidates.Count);
        foreach (var ingredientId in candidates)
        {
            var isDirect = directlyQueued.Contains(ingredientId);
            var recency  = recencyCounts.TryGetValue(ingredientId, out var rc) ? rc : 0;

            // Co-occurrence: count of pending jobs whose ingredients OVERLAP with this candidate's cohabitants
            var coJobs = 0;
            if (cohabitants.TryGetValue(ingredientId, out var habs))
            {
                foreach (var (_, jobBag) in pendingByJob)
                    if (jobBag.Any(habs.Contains)) coJobs++;
            }

            double score;
            string reason;
            if (isDirect)
            {
                score  = 1.0;
                reason = "Directly queued in pending job(s) — pre-warm certain.";
            }
            else
            {
                var coFrac  = (double)coJobs / totalPendingJobs;
                var recFrac = maxRecencyAmongCandidates > 0
                    ? (double)recency / maxRecencyAmongCandidates
                    : 0.0;
                score = Math.Clamp(p.CoOccurrenceWeight * coFrac + p.RecencyWeight * recFrac, 0.0, 1.0);
                reason = $"Co-occurrence {coJobs}/{totalPendingJobs} pending; recency {recency} use(s) in window.";
            }

            recs.Add(new AssetPrewarmRecommendation(
                IngredientId:         ingredientId,
                Score:                score,
                DirectlyQueued:       isDirect,
                RecencyCount:         recency,
                CoOccurrenceJobCount: coJobs,
                Reason:               reason));
        }

        var ranked = recs
            .Where(r => r.Score > 0)
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.IngredientId, StringComparer.Ordinal)
            .Take(p.MaxRecommendations)
            .ToList();

        return new AssetPrewarmReport(
            CandidatesConsidered: candidates.Count,
            RecommendationCount:  ranked.Count,
            Recommendations:      ranked,
            Reason:               $"Scored {candidates.Count} candidate(s); recommended top {ranked.Count}.");
    }
}
