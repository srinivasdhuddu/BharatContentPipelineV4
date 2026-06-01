using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChangePointSample
{
    public int T { get; }
    public double Value { get; }

    public ChangePointSample(int t, double value)
    {
        if (t < 0)
            throw new ArgumentOutOfRangeException(nameof(t), "T must be non-negative.");
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new ArgumentException("Value must be finite.", nameof(value));
        T = t;
        Value = value;
    }
}

public sealed record ChangePointReport(
    int SampleCount,
    double Mean,
    double Threshold,
    int ChangePointIndex,
    double MaxAbsCusum,
    bool Detected,
    IReadOnlyList<double> Cusum,
    string Reason);

public static class ChangePointDetector
{
    private const string Ns = "VL.cog.changepoint";

    public static ChangePointReport Detect(IEnumerable<ChangePointSample> samples, double threshold)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        if (double.IsNaN(threshold) || double.IsInfinity(threshold) || threshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be finite and positive.");

        var list = samples.ToList();
        if (list.Count < 2)
            throw new ArgumentException("At least 2 samples are required.", nameof(samples));

        int n = list.Count;
        double mean = list.Sum(s => s.Value) / n;

        var cusum = new double[n];
        double running = 0;
        int idxMax = 0;
        double maxAbs = 0;
        for (int i = 0; i < n; i++)
        {
            running += list[i].Value - mean;
            cusum[i] = running;
            if (Math.Abs(running) > maxAbs)
            {
                maxAbs = Math.Abs(running);
                idxMax = i;
            }
        }
        bool detected = maxAbs > threshold;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} n={1} mean={2:F6} k={3:F3} idx={4} maxAbsCusum={5:F4} detected={6}",
            Ns, n, mean, threshold, idxMax, maxAbs, detected);

        return new ChangePointReport(n, mean, threshold, idxMax, maxAbs, detected, cusum, reason);
    }
}
