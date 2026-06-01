using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record AnomalySample
{
    public string Id { get; }
    public double Value { get; }

    public AnomalySample(string id, double value)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id is required.", nameof(id));
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new ArgumentException("Value must be finite.", nameof(value));
        Id = id;
        Value = value;
    }
}

public sealed record AnomalyRow(string Id, double Value, double ZScore, bool Anomaly);

public sealed record AnomalyDetectionReport(
    int SampleCount,
    double Mean,
    double StdDev,
    double Threshold,
    int AnomalyCount,
    double MaxAbsZ,
    string TopAnomalyId,
    IReadOnlyList<AnomalyRow> Rows,
    string Reason);

public static class ZScoreAnomalyDetector
{
    private const string Ns = "VL.cog.zanomaly";

    public static AnomalyDetectionReport Detect(IEnumerable<AnomalySample> samples, double threshold = 3.0)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        if (double.IsNaN(threshold) || double.IsInfinity(threshold) || threshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be finite and positive.");

        var list = samples.ToList();
        if (list.Count < 2)
            throw new ArgumentException("At least 2 samples are required.", nameof(samples));

        int n = list.Count;
        double mean = list.Sum(s => s.Value) / n;
        double sse = 0;
        for (int i = 0; i < n; i++)
        {
            double d = list[i].Value - mean;
            sse += d * d;
        }
        double std = Math.Sqrt(sse / n);

        var rows = new List<AnomalyRow>(n);
        int anomalyCount = 0;
        double maxAbsZ = 0;
        string topId = list[0].Id;
        foreach (var s in list)
        {
            double z = std > 1e-12 ? (s.Value - mean) / std : 0;
            bool anomaly = Math.Abs(z) > threshold;
            if (anomaly) anomalyCount++;
            if (Math.Abs(z) > maxAbsZ)
            {
                maxAbsZ = Math.Abs(z);
                topId = s.Id;
            }
            rows.Add(new AnomalyRow(s.Id, s.Value, z, anomaly));
        }

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} mean={2:F6} std={3:F6} k={4:F3} anomalies={5} maxAbsZ={6:F4} topId={7}",
            Ns, n, mean, std, threshold, anomalyCount, maxAbsZ, topId);

        return new AnomalyDetectionReport(n, mean, std, threshold, anomalyCount, maxAbsZ, topId, rows, reason);
    }
}
