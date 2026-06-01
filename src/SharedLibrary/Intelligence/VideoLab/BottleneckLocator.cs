using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PipelineStage
{
    public string Name { get; }
    public double Capacity { get; }
    public double Load { get; }

    public PipelineStage(string name, double capacity, double load)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (double.IsNaN(capacity) || double.IsInfinity(capacity) || capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be finite and positive.");
        if (double.IsNaN(load) || double.IsInfinity(load) || load < 0)
            throw new ArgumentOutOfRangeException(nameof(load), "Load must be finite and non-negative.");
        Name = name;
        Capacity = capacity;
        Load = load;
    }
}

public sealed record BottleneckStageRow(string Name, double Capacity, double Load, double Utilisation, bool Overloaded);

public sealed record BottleneckLocatorReport(
    int StageCount,
    string BottleneckName,
    double BottleneckCapacity,
    double BottleneckUtilisation,
    int OverloadedCount,
    double Throughput,
    IReadOnlyList<BottleneckStageRow> Rows,
    string Reason);

public static class BottleneckLocator
{
    private const string Ns = "VL.cog.bottleneck";

    public static BottleneckLocatorReport Locate(IEnumerable<PipelineStage> stages)
    {
        if (stages is null) throw new ArgumentNullException(nameof(stages));
        var list = stages.ToList();
        if (list.Count == 0)
            throw new ArgumentException("At least 1 stage is required.", nameof(stages));

        var rows = new List<BottleneckStageRow>(list.Count);
        int idxMin = -1;
        double minCap = double.PositiveInfinity;
        int overloaded = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            double util = s.Load / s.Capacity;
            bool over = s.Load > s.Capacity;
            if (over) overloaded++;
            rows.Add(new BottleneckStageRow(s.Name, s.Capacity, s.Load, util, over));
            if (s.Capacity < minCap)
            {
                minCap = s.Capacity;
                idxMin = i;
            }
        }

        var bottleneck = rows[idxMin];
        double throughput = minCap;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} stages={1} bottleneck={2} cap={3:F3} util={4:F4} overloaded={5} throughput={6:F3}",
            Ns, list.Count, bottleneck.Name, bottleneck.Capacity, bottleneck.Utilisation, overloaded, throughput);

        return new BottleneckLocatorReport(
            list.Count, bottleneck.Name, bottleneck.Capacity, bottleneck.Utilisation,
            overloaded, throughput, rows, reason);
    }
}
