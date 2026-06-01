// ============================================================================
// WhatIfScenarioRunner — Innovation 5.9ap
// ============================================================================
// 64TH FUSION. The WHAT-IF axis. Given a baseline scalar Y₀ and a
// list of named scenarios — each a multiplicative delta δᵢ in [-1..∞)
// applied to Y₀ — compute Yᵢ = Y₀ * (1 + δᵢ), the absolute change
// (Yᵢ - Y₀), and rank scenarios by absolute change desc then name asc.
// Best/worst named per the highest/lowest projected outcome.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record WhatIfScenario(string Name, double RelativeDelta)
{
    public double RelativeDelta { get; init; } = !double.IsNaN(RelativeDelta) && RelativeDelta >= -1
        ? RelativeDelta : throw new ArgumentOutOfRangeException(nameof(RelativeDelta));
}

public sealed record WhatIfRow(
    string Name,
    double RelativeDelta,
    double ProjectedValue,
    double AbsoluteChange,
    int Rank);

public sealed record WhatIfReport(
    double Baseline,
    IReadOnlyList<WhatIfRow> Rows,
    string BestScenario,
    double BestValue,
    string WorstScenario,
    double WorstValue,
    string Reason);

public static class WhatIfScenarioRunner
{
    private const string Ns = "VL.cog.whatif";

    public static WhatIfReport Run(double baseline, IReadOnlyList<WhatIfScenario> scenarios)
    {
        if (double.IsNaN(baseline)) throw new ArgumentOutOfRangeException(nameof(baseline));
        ArgumentNullException.ThrowIfNull(scenarios);

        if (scenarios.Count == 0)
        {
            return new WhatIfReport(
                Baseline: baseline,
                Rows: Array.Empty<WhatIfRow>(),
                BestScenario: string.Empty,
                BestValue: baseline,
                WorstScenario: string.Empty,
                WorstValue: baseline,
                Reason: $"{Ns}: no scenarios; baseline={baseline:0.000}.");
        }

        foreach (var s in scenarios)
            if (s is null) throw new ArgumentException("Scenario is null.", nameof(scenarios));

        var ranked = scenarios
            .Select(s => new
            {
                Src = s,
                Projected = baseline * (1 + s.RelativeDelta),
                Abs = Math.Abs(baseline * s.RelativeDelta),
            })
            .OrderByDescending(x => x.Abs)
            .ThenBy(x => x.Src.Name ?? string.Empty, StringComparer.Ordinal)
            .Select((x, i) => new WhatIfRow(
                x.Src.Name ?? string.Empty,
                x.Src.RelativeDelta,
                x.Projected,
                x.Projected - baseline,
                i + 1))
            .ToArray();

        var best = ranked.OrderByDescending(r => r.ProjectedValue)
                          .ThenBy(r => r.Name, StringComparer.Ordinal)
                          .First();
        var worst = ranked.OrderBy(r => r.ProjectedValue)
                          .ThenBy(r => r.Name, StringComparer.Ordinal)
                          .First();

        return new WhatIfReport(
            Baseline: baseline,
            Rows: ranked,
            BestScenario: best.Name,
            BestValue: best.ProjectedValue,
            WorstScenario: worst.Name,
            WorstValue: worst.ProjectedValue,
            Reason: $"{Ns}: {ranked.Length} scenario(s); baseline={baseline:0.000}, best='{best.Name}'={best.ProjectedValue:0.000}, worst='{worst.Name}'={worst.ProjectedValue:0.000}.");
    }
}
