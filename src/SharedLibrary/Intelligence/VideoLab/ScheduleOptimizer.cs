// ============================================================================
// ScheduleOptimizer — Innovation 5.9as
// ============================================================================
// 67TH FUSION. The SCHEDULE axis. Given a set of jobs with duration,
// deadline, and weight, project an order minimising total weighted
// tardiness using the WSPT/EDF heuristic family. We use Weighted
// Shortest Processing Time first (Smith's rule) — sort by weight/duration
// descending, ties broken by earliest deadline then job name.
//
// For each job we compute completion time as the running prefix sum of
// durations, lateness = max(0, completion - deadline), and weighted
// tardiness = weight * lateness.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ScheduleJob(string Name, double Duration, double Deadline, double Weight)
{
    public string Name { get; } = Validate(Name, Duration, Weight);

    private static string Validate(string name, double duration, double weight)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(duration > 0))
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be > 0.");
        if (!(weight >= 0))
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be >= 0.");
        return name;
    }
}

public sealed record ScheduleRow(
    int Order,
    string Name,
    double Duration,
    double Deadline,
    double Weight,
    double CompletionTime,
    double Lateness,
    double WeightedTardiness);

public sealed record ScheduleReport(
    int JobCount,
    double Makespan,
    double TotalWeightedTardiness,
    int LateJobCount,
    IReadOnlyList<ScheduleRow> Rows,
    string Reason);

public static class ScheduleOptimizer
{
    private const string Ns = "VL.cog.schedule";

    public static ScheduleReport Plan(IEnumerable<ScheduleJob> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        var ordered = jobs
            .OrderByDescending(j => j.Weight / j.Duration)
            .ThenBy(j => j.Deadline)
            .ThenBy(j => j.Name, StringComparer.Ordinal)
            .ToArray();

        var rows = new List<ScheduleRow>(ordered.Length);
        double clock = 0;
        double totalTardiness = 0;
        int lateCount = 0;

        for (int i = 0; i < ordered.Length; i++)
        {
            var j = ordered[i];
            clock += j.Duration;
            double lateness = Math.Max(0, clock - j.Deadline);
            double tardiness = j.Weight * lateness;
            if (lateness > 0) lateCount++;
            totalTardiness += tardiness;
            rows.Add(new ScheduleRow(i + 1, j.Name, j.Duration, j.Deadline, j.Weight, clock, lateness, tardiness));
        }

        string reason = $"{Ns}: WSPT order over {ordered.Length} job(s); makespan={clock:F3}, totalWeightedTardiness={totalTardiness:F3}, late={lateCount}.";
        return new ScheduleReport(ordered.Length, clock, totalTardiness, lateCount, rows, reason);
    }
}
