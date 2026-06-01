using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RecommendationItem
{
    public string Id { get; }
    public IReadOnlyDictionary<string, double> Features { get; }
    public double Novelty { get; }

    public RecommendationItem(string id, IReadOnlyDictionary<string, double> features, double novelty = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id is required.", nameof(id));
        if (features is null) throw new ArgumentNullException(nameof(features));
        if (features.Count == 0)
            throw new ArgumentException("Features are required.", nameof(features));
        if (double.IsNaN(novelty) || double.IsInfinity(novelty) || novelty < 0 || novelty > 1)
            throw new ArgumentOutOfRangeException(nameof(novelty), "Novelty must be in [0,1].");
        foreach (var kv in features)
        {
            if (double.IsNaN(kv.Value) || double.IsInfinity(kv.Value))
                throw new ArgumentException("Feature values must be finite.", nameof(features));
        }
        Id = id;
        Features = features;
        Novelty = novelty;
    }
}

public sealed record RecommendationRow(string Id, double Similarity, double Novelty, double Score, int Rank);

public sealed record RecommendationRankingReport(
    int ItemCount,
    double NoveltyBoost,
    string TopItem,
    double TopScore,
    IReadOnlyList<RecommendationRow> Rows,
    string Reason);

public static class RecommendationRanker
{
    private const string Ns = "VL.cog.recommend";

    public static RecommendationRankingReport Rank(
        IReadOnlyDictionary<string, double> userProfile,
        IEnumerable<RecommendationItem> items,
        double noveltyBoost = 0)
    {
        if (userProfile is null) throw new ArgumentNullException(nameof(userProfile));
        if (userProfile.Count == 0)
            throw new ArgumentException("User profile must contain at least 1 feature.", nameof(userProfile));
        if (items is null) throw new ArgumentNullException(nameof(items));
        if (double.IsNaN(noveltyBoost) || double.IsInfinity(noveltyBoost) || noveltyBoost < 0 || noveltyBoost > 1)
            throw new ArgumentOutOfRangeException(nameof(noveltyBoost), "Novelty boost must be in [0,1].");

        var list = items.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 item is required.", nameof(items));

        double userNorm = Math.Sqrt(userProfile.Values.Sum(v => v * v));

        var scored = list.Select(it =>
        {
            double dot = 0;
            double itemNormSq = 0;
            foreach (var kv in it.Features)
            {
                itemNormSq += kv.Value * kv.Value;
                if (userProfile.TryGetValue(kv.Key, out var uv))
                    dot += uv * kv.Value;
            }
            double itemNorm = Math.Sqrt(itemNormSq);
            double sim = (userNorm > 1e-12 && itemNorm > 1e-12) ? dot / (userNorm * itemNorm) : 0;
            double score = (1 - noveltyBoost) * sim + noveltyBoost * it.Novelty;
            return (it.Id, sim, it.Novelty, score);
        })
        .OrderByDescending(t => t.score)
        .ThenBy(t => t.Id, StringComparer.Ordinal)
        .ToList();

        var rows = scored
            .Select((t, i) => new RecommendationRow(t.Id, t.sim, t.Novelty, t.score, i + 1))
            .ToList();

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} items={1} boost={2:F3} top={3} topScore={4:F4}",
            Ns, list.Count, noveltyBoost, rows[0].Id, rows[0].Score);

        return new RecommendationRankingReport(list.Count, noveltyBoost, rows[0].Id, rows[0].Score, rows, reason);
    }
}
