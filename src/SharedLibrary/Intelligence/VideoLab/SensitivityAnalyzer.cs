// ============================================================================
// SensitivityAnalyzer — Innovation 5.9aq
// ============================================================================
// 65TH FUSION. The SENSITIVITY axis. Given a baseline output Y₀ and a
// list of (input name, baseline value, perturbation Δx, perturbed
// output Y₁) entries, compute the finite-difference partial sensitivity
//   ∂Y/∂x ≈ (Y₁ - Y₀) / Δx
// and the elasticity (ΔY/Y₀) / (Δx/x₀) when both x₀ and Y₀ are
// non-zero. Rank inputs by |elasticity| desc then |sensitivity| desc
// then name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SensitivityProbe(string InputName, double InputBaseline, double InputDelta, double PerturbedOutput)
{
    public double InputDelta { get; init; } = InputDelta != 0 && !double.IsNaN(InputDelta)
        ? InputDelta : throw new ArgumentOutOfRangeException(nameof(InputDelta));
}

public sealed record SensitivityRow(
    string InputName,
    double InputBaseline,
    double InputDelta,
    double OutputDelta,
    double Sensitivity,
    double Elasticity,
    int Rank);

public sealed record SensitivityReport(
    double OutputBaseline,
    IReadOnlyList<SensitivityRow> Rows,
    string MostSensitiveInput,
    string Reason);

public static class SensitivityAnalyzer
{
    private const string Ns = "VL.cog.sensitivity";

    public static SensitivityReport Analyze(double outputBaseline, IReadOnlyList<SensitivityProbe> probes)
    {
        if (double.IsNaN(outputBaseline)) throw new ArgumentOutOfRangeException(nameof(outputBaseline));
        ArgumentNullException.ThrowIfNull(probes);

        if (probes.Count == 0)
        {
            return new SensitivityReport(
                OutputBaseline: outputBaseline,
                Rows: Array.Empty<SensitivityRow>(),
                MostSensitiveInput: string.Empty,
                Reason: $"{Ns}: no probes; baseline={outputBaseline:0.000}.");
        }

        foreach (var p in probes)
            if (p is null) throw new ArgumentException("Probe is null.", nameof(probes));

        var rows = probes
            .Select(p =>
            {
                double dy = p.PerturbedOutput - outputBaseline;
                double sens = dy / p.InputDelta;
                double elasticity = (outputBaseline != 0 && p.InputBaseline != 0)
                    ? (dy / outputBaseline) / (p.InputDelta / p.InputBaseline)
                    : 0.0;
                return new
                {
                    Src = p,
                    Dy = dy,
                    Sens = sens,
                    Elastic = elasticity,
                };
            })
            .OrderByDescending(x => Math.Abs(x.Elastic))
            .ThenByDescending(x => Math.Abs(x.Sens))
            .ThenBy(x => x.Src.InputName ?? string.Empty, StringComparer.Ordinal)
            .Select((x, i) => new SensitivityRow(
                x.Src.InputName ?? string.Empty,
                x.Src.InputBaseline,
                x.Src.InputDelta,
                x.Dy,
                x.Sens,
                x.Elastic,
                i + 1))
            .ToArray();

        return new SensitivityReport(
            OutputBaseline: outputBaseline,
            Rows: rows,
            MostSensitiveInput: rows[0].InputName,
            Reason: $"{Ns}: {rows.Length} probe(s); top='{rows[0].InputName}' elasticity={rows[0].Elasticity:0.000}, sensitivity={rows[0].Sensitivity:0.000}.");
    }
}
