// ============================================================================
// ChurnRiskScorer — Innovation 5.9bv
// ============================================================================
// 96TH FUSION. The CHURN-RISK axis. Given a set of subscribers each
// described by normalised feature scores in [0,1] (recency, frequency,
// engagement, satisfaction) and a feature-weight map, project a churn
// probability via:
//
//   risk = sum(w_f * (1 - x_f)) / sum(w_f)             # [0,1]
//
// Higher feature value → safer; risk inverts that. Risk band:
//   risk < 0.33  → "low"
//   risk < 0.66  → "medium"
//   else         → "high"
//
// Reports per-subscriber row sorted by Risk desc, plus band counts.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChurnSubscriber(string Id, double Recency, double Frequency, double Engagement, double Satisfaction)
{
    public string Id { get; } = Validate(Id, Recency, Frequency, Engagement, Satisfaction);

    private static string Validate(string id, double r, double f, double e, double s)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id required.", nameof(id));
        Range(r, nameof(r));
        Range(f, nameof(f));
        Range(e, nameof(e));
        Range(s, nameof(s));
        return id;
    }

    private static void Range(double v, string name)
    {
        if (v < 0 || v > 1)
            throw new ArgumentOutOfRangeException(name, "Feature must be in [0,1].");
    }
}

public sealed record ChurnFeatureWeights(double Recency, double Frequency, double Engagement, double Satisfaction)
{
    public ChurnFeatureWeights() : this(1, 1, 1, 1) { }

    public double Recency { get; } = NonNeg(Recency, nameof(Recency));
    public double Frequency { get; } = NonNeg(Frequency, nameof(Frequency));
    public double Engagement { get; } = NonNeg(Engagement, nameof(Engagement));
    public double Satisfaction { get; } = NonNeg(Satisfaction, nameof(Satisfaction));

    public double Total => Recency + Frequency + Engagement + Satisfaction;

    private static double NonNeg(double v, string name) =>
        v < 0 ? throw new ArgumentOutOfRangeException(name, "Weight must be >= 0.") : v;
}

public sealed record ChurnRow(string Id, double Risk, string Band);

public sealed record ChurnRiskReport(
    int SubscriberCount,
    int LowCount,
    int MediumCount,
    int HighCount,
    double MeanRisk,
    IReadOnlyList<ChurnRow> Rows,
    string Reason);

public static class ChurnRiskScorer
{
    private const string Ns = "VL.cog.churnrisk";

    public static ChurnRiskReport Score(IEnumerable<ChurnSubscriber> subscribers, ChurnFeatureWeights? weights = null)
    {
        ArgumentNullException.ThrowIfNull(subscribers);
        var w = weights ?? new ChurnFeatureWeights();
        if (w.Total <= 0)
            throw new ArgumentException("Weights must sum to > 0.", nameof(weights));

        var arr = subscribers.ToArray();
        var rows = arr.Select(s =>
        {
            double risk = (w.Recency * (1 - s.Recency) + w.Frequency * (1 - s.Frequency)
                         + w.Engagement * (1 - s.Engagement) + w.Satisfaction * (1 - s.Satisfaction)) / w.Total;
            string band = risk < 0.33 ? "low" : risk < 0.66 ? "medium" : "high";
            return new ChurnRow(s.Id, risk, band);
        })
        .OrderByDescending(r => r.Risk)
        .ThenBy(r => r.Id, StringComparer.Ordinal)
        .ToList();

        int low = rows.Count(r => r.Band == "low");
        int mid = rows.Count(r => r.Band == "medium");
        int high = rows.Count(r => r.Band == "high");
        double mean = rows.Count == 0 ? 0 : rows.Average(r => r.Risk);

        string reason = $"{Ns}: {arr.Length} subscriber(s); risk bands low={low}, medium={mid}, high={high}; meanRisk={mean:F3}.";
        return new ChurnRiskReport(arr.Length, low, mid, high, mean, rows, reason);
    }
}
