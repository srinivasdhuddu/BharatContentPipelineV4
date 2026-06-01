using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ScalingDemandPoint
{
    public string Window { get; }
    public double Qps { get; }

    public ScalingDemandPoint(string window, double qps)
    {
        if (string.IsNullOrWhiteSpace(window))
            throw new ArgumentException("Window is required.", nameof(window));
        if (double.IsNaN(qps) || double.IsInfinity(qps) || qps < 0)
            throw new ArgumentOutOfRangeException(nameof(qps), "Qps must be finite and non-negative.");
        Window = window;
        Qps = qps;
    }
}

public sealed record ScalingProjectionRow(string Window, double Qps, int RequiredReplicas, double Headroom);

public sealed record ScalingProjectionReport(
    int WindowCount,
    double PerReplicaQps,
    double SafetyFactor,
    int PeakReplicas,
    int MinReplicas,
    double MeanReplicas,
    IReadOnlyList<ScalingProjectionRow> Rows,
    string Reason);

public static class ScalingProjector
{
    private const string Ns = "VL.cog.scaling";

    public static ScalingProjectionReport Project(
        IEnumerable<ScalingDemandPoint> demands,
        double perReplicaQps,
        double safetyFactor = 1.0,
        int minReplicas = 1)
    {
        if (demands is null) throw new ArgumentNullException(nameof(demands));
        if (double.IsNaN(perReplicaQps) || double.IsInfinity(perReplicaQps) || perReplicaQps <= 0)
            throw new ArgumentOutOfRangeException(nameof(perReplicaQps), "Per-replica QPS must be finite and positive.");
        if (double.IsNaN(safetyFactor) || double.IsInfinity(safetyFactor) || safetyFactor < 1.0)
            throw new ArgumentOutOfRangeException(nameof(safetyFactor), "Safety factor must be finite and >= 1.");
        if (minReplicas < 0)
            throw new ArgumentOutOfRangeException(nameof(minReplicas), "Min replicas must be non-negative.");

        var list = demands.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 demand point is required.", nameof(demands));

        var rows = new List<ScalingProjectionRow>(list.Count);
        int peak = 0;
        int min = int.MaxValue;
        double sum = 0;
        foreach (var d in list)
        {
            double effective = d.Qps * safetyFactor;
            int replicas = (int)Math.Ceiling(effective / perReplicaQps);
            if (replicas < minReplicas) replicas = minReplicas;
            double headroom = replicas * perReplicaQps - d.Qps;
            rows.Add(new ScalingProjectionRow(d.Window, d.Qps, replicas, headroom));
            if (replicas > peak) peak = replicas;
            if (replicas < min) min = replicas;
            sum += replicas;
        }
        double mean = sum / list.Count;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} windows={1} perReplica={2:F3} safety={3:F3} peak={4} min={5} mean={6:F3}",
            Ns, list.Count, perReplicaQps, safetyFactor, peak, min, mean);

        return new ScalingProjectionReport(list.Count, perReplicaQps, safetyFactor, peak, min, mean, rows, reason);
    }
}
