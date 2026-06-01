using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PreferenceInteraction
{
    public string Feature { get; }
    public double Weight { get; }
    public double Signal { get; }

    public PreferenceInteraction(string feature, double weight, double signal)
    {
        if (string.IsNullOrWhiteSpace(feature))
            throw new ArgumentException("Feature is required.", nameof(feature));
        if (double.IsNaN(weight) || double.IsInfinity(weight) || weight < 0)
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be finite and non-negative.");
        if (double.IsNaN(signal) || double.IsInfinity(signal) || signal < 0 || signal > 1)
            throw new ArgumentOutOfRangeException(nameof(signal), "Signal must be in [0,1].");
        Feature = feature;
        Weight = weight;
        Signal = signal;
    }
}

public sealed record PreferenceFeatureRow(string Feature, double WeightSum, double WeightedSignalSum, double Affinity);

public sealed record PreferenceProfileReport(
    int InteractionCount,
    int FeatureCount,
    double TotalWeight,
    string TopFeature,
    double TopAffinity,
    IReadOnlyList<PreferenceFeatureRow> Rows,
    string Reason);

public static class PreferenceProfiler
{
    private const string Ns = "VL.cog.preference";

    public static PreferenceProfileReport Profile(IEnumerable<PreferenceInteraction> interactions)
    {
        if (interactions is null) throw new ArgumentNullException(nameof(interactions));
        var list = interactions.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 interaction is required.", nameof(interactions));

        var bucket = new Dictionary<string, (double w, double ws)>(StringComparer.Ordinal);
        double totalWeight = 0;
        foreach (var it in list)
        {
            if (!bucket.TryGetValue(it.Feature, out var agg)) agg = (0, 0);
            bucket[it.Feature] = (agg.w + it.Weight, agg.ws + it.Weight * it.Signal);
            totalWeight += it.Weight;
        }

        var rows = bucket
            .Select(kv => new PreferenceFeatureRow(
                kv.Key,
                kv.Value.w,
                kv.Value.ws,
                kv.Value.w > 1e-12 ? kv.Value.ws / kv.Value.w : 0))
            .OrderByDescending(r => r.Affinity)
            .ThenBy(r => r.Feature, StringComparer.Ordinal)
            .ToList();

        string topFeature = rows[0].Feature;
        double topAffinity = rows[0].Affinity;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} interactions={1} features={2} totalW={3:F4} top={4} topAff={5:F4}",
            Ns, list.Count, rows.Count, totalWeight, topFeature, topAffinity);

        return new PreferenceProfileReport(list.Count, rows.Count, totalWeight, topFeature, topAffinity, rows, reason);
    }
}
