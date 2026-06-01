// ============================================================================
// ChaosScenarioProjector — Innovation 5.9x
// ============================================================================
// 46TH FUSION. The CHAOS-PROJECTION axis. Given a baseline daily
// throughput and a list of named chaos scenarios — each with an
// independent failure probability and a throughput multiplier in [0..1]
// applied during the failure — project the expected throughput under
// each scenario and the worst-case scenario.
//
// expected_i = baseline * (probability * multiplier + (1 - probability)).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChaosScenario(string Name, double Probability, double ThroughputMultiplier)
{
    public double Probability { get; init; } = Probability is >= 0 and <= 1
        ? Probability
        : throw new ArgumentOutOfRangeException(nameof(Probability));

    public double ThroughputMultiplier { get; init; } = ThroughputMultiplier is >= 0 and <= 1
        ? ThroughputMultiplier
        : throw new ArgumentOutOfRangeException(nameof(ThroughputMultiplier));
}

public sealed record ChaosProjection(
    string Name,
    double Probability,
    double Multiplier,
    double ExpectedThroughput);

public sealed record ChaosProjectionReport(
    double BaselineThroughput,
    IReadOnlyList<ChaosProjection> Projections,
    string WorstScenario,
    double WorstExpectedThroughput,
    string Reason);

public static class ChaosScenarioProjector
{
    private const string Ns = "VL.cog.chaos";

    public static ChaosProjectionReport Project(
        double baselineThroughput,
        IReadOnlyList<ChaosScenario> scenarios)
    {
        if (baselineThroughput < 0 || double.IsNaN(baselineThroughput))
            throw new ArgumentOutOfRangeException(nameof(baselineThroughput));
        ArgumentNullException.ThrowIfNull(scenarios);

        if (scenarios.Count == 0)
        {
            return new ChaosProjectionReport(
                BaselineThroughput: baselineThroughput,
                Projections: Array.Empty<ChaosProjection>(),
                WorstScenario: string.Empty,
                WorstExpectedThroughput: baselineThroughput,
                Reason: $"{Ns}: no scenarios; baseline={baselineThroughput:0.000}.");
        }

        var raw = new List<ChaosProjection>(scenarios.Count);
        foreach (var s in scenarios)
        {
            if (s is null) throw new ArgumentException("Scenario is null.", nameof(scenarios));
            var expected = baselineThroughput * (s.Probability * s.ThroughputMultiplier + (1 - s.Probability));
            raw.Add(new ChaosProjection(s.Name ?? string.Empty, s.Probability, s.ThroughputMultiplier, expected));
        }

        var ordered = raw
            .OrderBy(p => p.ExpectedThroughput)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToArray();

        var worst = ordered[0];
        return new ChaosProjectionReport(
            BaselineThroughput: baselineThroughput,
            Projections: ordered,
            WorstScenario: worst.Name,
            WorstExpectedThroughput: worst.ExpectedThroughput,
            Reason: $"{Ns}: {ordered.Length} scenario(s); worst='{worst.Name}' @ {worst.ExpectedThroughput:0.000}.");
    }
}
