using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FeatureSample(IReadOnlyDictionary<string, string> Features, string Target);

public sealed record InformationGainRow(string Feature, double InformationGain, double SplitInfo, double GainRatio);

public sealed record InformationGainReport(
    int SampleCount,
    double BaseEntropy,
    string TopFeature,
    IReadOnlyList<InformationGainRow> Rankings,
    string Reason);

public static class InformationGainRanker
{
    private const string Ns = "VL.cog.gain";

    public static InformationGainReport Rank(
        IReadOnlyList<FeatureSample> samples,
        IReadOnlyList<string> features)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        if (features is null) throw new ArgumentNullException(nameof(features));
        if (samples.Count == 0)
            throw new ArgumentException("At least 1 sample required.", nameof(samples));
        if (features.Count == 0)
            throw new ArgumentException("At least 1 feature required.", nameof(features));

        // Validate feature names + samples up front.
        foreach (var f in features)
        {
            if (string.IsNullOrWhiteSpace(f))
                throw new ArgumentException("Feature name required.", nameof(features));
        }
        foreach (var s in samples)
        {
            if (s is null || s.Features is null || string.IsNullOrWhiteSpace(s.Target))
                throw new ArgumentException("Sample.Target required and Features non-null.", nameof(samples));
        }

        var n = samples.Count;

        double EntropyOf(IEnumerable<FeatureSample> rows)
        {
            var counts = new Dictionary<string, long>(StringComparer.Ordinal);
            long total = 0;
            foreach (var r in rows)
            {
                counts[r.Target] = counts.TryGetValue(r.Target, out var v) ? v + 1 : 1;
                total += 1;
            }
            if (total == 0) return 0.0;
            double h = 0.0;
            foreach (var c in counts.Values)
            {
                var p = (double)c / total;
                if (p > 0) h -= p * Math.Log2(p);
            }
            return h;
        }

        var baseH = EntropyOf(samples);

        // For each feature: IG = H(target) - sum_v (|S_v|/|S|) * H(S_v)
        // SplitInfo = -sum_v (|S_v|/|S|) * log2(|S_v|/|S|) ; GainRatio = IG / SplitInfo
        var rows = new List<InformationGainRow>(features.Count);
        foreach (var f in features)
        {
            var groups = new Dictionary<string, List<FeatureSample>>(StringComparer.Ordinal);
            foreach (var s in samples)
            {
                if (!s.Features.TryGetValue(f, out var val) || string.IsNullOrWhiteSpace(val))
                    throw new ArgumentException(
                        $"Sample missing feature '{f}'.", nameof(samples));
                if (!groups.TryGetValue(val, out var list))
                {
                    list = new List<FeatureSample>();
                    groups[val] = list;
                }
                list.Add(s);
            }

            double weighted = 0.0, splitInfo = 0.0;
            foreach (var kv in groups)
            {
                var w = (double)kv.Value.Count / n;
                weighted += w * EntropyOf(kv.Value);
                if (w > 0) splitInfo -= w * Math.Log2(w);
            }
            var ig = baseH - weighted;
            if (ig < 0) ig = 0;
            var ratio = splitInfo > 0 ? ig / splitInfo : 0.0;
            rows.Add(new InformationGainRow(f, ig, splitInfo, ratio));
        }

        var ordered = rows
            .OrderByDescending(r => r.InformationGain)
            .ThenBy(r => r.Feature, StringComparer.Ordinal)
            .ToArray();
        var top = ordered[0].Feature;

        return new InformationGainReport(
            n,
            baseH,
            top,
            ordered,
            $"{Ns}: top={top}, IG={ordered[0].InformationGain:F4} bits");
    }
}
