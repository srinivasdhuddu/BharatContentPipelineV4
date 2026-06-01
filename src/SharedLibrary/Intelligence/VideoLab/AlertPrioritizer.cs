// ============================================================================
// AlertPrioritizer — Innovation 5.9ad
// ============================================================================
// 52ND FUSION. The ALERT-PRIORITIZATION axis. Given alerts each with
// severity, likelihood, and blast-radius (all in [0..1]), compute
// priority score = severity * likelihood * blastRadius. Order desc and
// rank from 1. Operator gets a single-list of what to look at first.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Alert(string AlertId, double Severity, double Likelihood, double BlastRadius)
{
    public double Severity { get; init; } = Severity is >= 0 and <= 1
        ? Severity : throw new ArgumentOutOfRangeException(nameof(Severity));

    public double Likelihood { get; init; } = Likelihood is >= 0 and <= 1
        ? Likelihood : throw new ArgumentOutOfRangeException(nameof(Likelihood));

    public double BlastRadius { get; init; } = BlastRadius is >= 0 and <= 1
        ? BlastRadius : throw new ArgumentOutOfRangeException(nameof(BlastRadius));
}

public sealed record PrioritizedAlert(
    string AlertId,
    double Severity,
    double Likelihood,
    double BlastRadius,
    double Priority,
    int Rank);

public sealed record AlertPriorityReport(
    IReadOnlyList<PrioritizedAlert> Alerts,
    int AlertCount,
    double TopPriority,
    string Reason);

public static class AlertPrioritizer
{
    private const string Ns = "VL.cog.alert";

    public static AlertPriorityReport Prioritize(IReadOnlyList<Alert> alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);

        if (alerts.Count == 0)
        {
            return new AlertPriorityReport(
                Alerts: Array.Empty<PrioritizedAlert>(),
                AlertCount: 0,
                TopPriority: 0,
                Reason: $"{Ns}: no alerts.");
        }

        foreach (var a in alerts)
            if (a is null) throw new ArgumentException("Alert is null.", nameof(alerts));

        var scored = alerts
            .Select(a => new
            {
                Src = a,
                Score = a.Severity * a.Likelihood * a.BlastRadius,
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Src.AlertId ?? string.Empty, StringComparer.Ordinal)
            .Select((x, i) => new PrioritizedAlert(
                x.Src.AlertId ?? string.Empty,
                x.Src.Severity,
                x.Src.Likelihood,
                x.Src.BlastRadius,
                x.Score,
                i + 1))
            .ToArray();

        return new AlertPriorityReport(
            Alerts: scored,
            AlertCount: scored.Length,
            TopPriority: scored[0].Priority,
            Reason: $"{Ns}: {scored.Length} alert(s); top='{scored[0].AlertId}' @ {scored[0].Priority:0.000}.");
    }
}
