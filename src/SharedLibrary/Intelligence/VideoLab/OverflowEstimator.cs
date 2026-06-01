using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OverflowInterval
{
    public string Label { get; }
    public double Demand { get; }
    public double Capacity { get; }
    public double Duration { get; }

    public OverflowInterval(string label, double demand, double capacity, double duration)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Label is required.", nameof(label));
        if (double.IsNaN(demand) || double.IsInfinity(demand) || demand < 0)
            throw new ArgumentOutOfRangeException(nameof(demand), "Demand must be finite and non-negative.");
        if (double.IsNaN(capacity) || double.IsInfinity(capacity) || capacity < 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be finite and non-negative.");
        if (double.IsNaN(duration) || double.IsInfinity(duration) || duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be finite and positive.");
        Label = label;
        Demand = demand;
        Capacity = capacity;
        Duration = duration;
    }
}

public sealed record OverflowIntervalRow(
    string Label,
    double Demand,
    double Capacity,
    double Duration,
    double Excess,
    double Volume,
    bool Overflowing);

public sealed record OverflowEstimateReport(
    int IntervalCount,
    int OverflowingCount,
    double TotalDuration,
    double OverflowDuration,
    double TotalVolume,
    double PeakExcess,
    double DutyCycle,
    IReadOnlyList<OverflowIntervalRow> Rows,
    string Reason);

public static class OverflowEstimator
{
    private const string Ns = "VL.cog.overflow";

    public static OverflowEstimateReport Estimate(IEnumerable<OverflowInterval> intervals)
    {
        if (intervals is null) throw new ArgumentNullException(nameof(intervals));
        var list = intervals.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 interval is required.", nameof(intervals));

        var rows = new List<OverflowIntervalRow>(list.Count);
        int overflowing = 0;
        double totalDuration = 0;
        double overflowDuration = 0;
        double totalVolume = 0;
        double peakExcess = 0;
        foreach (var iv in list)
        {
            double excess = iv.Demand - iv.Capacity;
            bool over = excess > 0;
            double volume = over ? excess * iv.Duration : 0;
            if (over)
            {
                overflowing++;
                overflowDuration += iv.Duration;
                totalVolume += volume;
                if (excess > peakExcess) peakExcess = excess;
            }
            totalDuration += iv.Duration;
            rows.Add(new OverflowIntervalRow(iv.Label, iv.Demand, iv.Capacity, iv.Duration, excess, volume, over));
        }
        double dutyCycle = totalDuration > 0 ? overflowDuration / totalDuration : 0;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} intervals={1} overflowing={2} totalDur={3:F3} overflowDur={4:F3} volume={5:F3} peak={6:F3} duty={7:F4}",
            Ns, list.Count, overflowing, totalDuration, overflowDuration, totalVolume, peakExcess, dutyCycle);

        return new OverflowEstimateReport(
            list.Count, overflowing, totalDuration, overflowDuration,
            totalVolume, peakExcess, dutyCycle, rows, reason);
    }
}
