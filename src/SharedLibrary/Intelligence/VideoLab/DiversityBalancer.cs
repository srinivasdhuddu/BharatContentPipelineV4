using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DiversityCandidate
{
    public string Id { get; }
    public double Relevance { get; }
    public IReadOnlyDictionary<string, double> Features { get; }

    public DiversityCandidate(string id, double relevance, IReadOnlyDictionary<string, double> features)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id is required.", nameof(id));
        if (double.IsNaN(relevance) || double.IsInfinity(relevance))
            throw new ArgumentException("Relevance must be finite.", nameof(relevance));
        if (features is null) throw new ArgumentNullException(nameof(features));
        if (features.Count == 0)
            throw new ArgumentException("Features required.", nameof(features));
        foreach (var kv in features)
        {
            if (double.IsNaN(kv.Value) || double.IsInfinity(kv.Value))
                throw new ArgumentException("Feature values must be finite.", nameof(features));
        }
        Id = id;
        Relevance = relevance;
        Features = features;
    }
}

public sealed record DiversityRow(string Id, double Relevance, double MaxSimToSelected, double MmrScore, int Position);

public sealed record DiversityBalancingReport(
    int CandidateCount,
    int SelectedCount,
    double Lambda,
    double MeanRelevance,
    double MeanPairwiseSimilarity,
    IReadOnlyList<DiversityRow> Selected,
    string Reason);

public static class DiversityBalancer
{
    private const string Ns = "VL.cog.diversity";

    public static DiversityBalancingReport Balance(
        IEnumerable<DiversityCandidate> candidates,
        int k,
        double lambda)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (k <= 0)
            throw new ArgumentOutOfRangeException(nameof(k), "k must be positive.");
        if (double.IsNaN(lambda) || double.IsInfinity(lambda) || lambda < 0 || lambda > 1)
            throw new ArgumentOutOfRangeException(nameof(lambda), "Lambda must be in [0,1].");

        var pool = candidates.ToList();
        if (pool.Count == 0)
            throw new ArgumentException("At least 1 candidate is required.", nameof(candidates));

        int take = Math.Min(k, pool.Count);
        var selected = new List<DiversityRow>(take);
        var picked = new List<DiversityCandidate>(take);

        for (int pos = 0; pos < take; pos++)
        {
            DiversityCandidate? best = null;
            double bestScore = double.NegativeInfinity;
            double bestMaxSim = 0;
            string bestId = "";
            foreach (var c in pool)
            {
                if (picked.Any(p => p.Id == c.Id)) continue;
                double maxSim = 0;
                foreach (var p in picked)
                {
                    double s = Cosine(c.Features, p.Features);
                    if (s > maxSim) maxSim = s;
                }
                double mmr = lambda * c.Relevance - (1 - lambda) * maxSim;
                if (mmr > bestScore || (mmr == bestScore && (best is null || string.CompareOrdinal(c.Id, bestId) < 0)))
                {
                    bestScore = mmr;
                    best = c;
                    bestMaxSim = maxSim;
                    bestId = c.Id;
                }
            }
            picked.Add(best!);
            selected.Add(new DiversityRow(best!.Id, best.Relevance, bestMaxSim, bestScore, pos + 1));
        }

        double meanRel = selected.Average(r => r.Relevance);
        double meanPair = 0;
        int pairs = 0;
        for (int i = 0; i < picked.Count; i++)
        {
            for (int j = i + 1; j < picked.Count; j++)
            {
                meanPair += Cosine(picked[i].Features, picked[j].Features);
                pairs++;
            }
        }
        if (pairs > 0) meanPair /= pairs;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} pool={1} k={2} lambda={3:F3} meanRel={4:F4} meanPairSim={5:F4}",
            Ns, pool.Count, take, lambda, meanRel, meanPair);

        return new DiversityBalancingReport(pool.Count, take, lambda, meanRel, meanPair, selected, reason);
    }

    private static double Cosine(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b)
    {
        double dot = 0, na = 0, nb = 0;
        foreach (var kv in a)
        {
            na += kv.Value * kv.Value;
            if (b.TryGetValue(kv.Key, out var bv)) dot += kv.Value * bv;
        }
        foreach (var kv in b) nb += kv.Value * kv.Value;
        double denom = Math.Sqrt(na) * Math.Sqrt(nb);
        return denom > 1e-12 ? dot / denom : 0;
    }
}
