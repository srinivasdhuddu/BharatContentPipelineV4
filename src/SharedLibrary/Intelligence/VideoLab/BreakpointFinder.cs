// ============================================================================
// BreakpointFinder — Innovation 5.9ar
// ============================================================================
// 66TH FUSION. The BREAKPOINT axis. Given an ordered, monotone series
// of (input x, output y) probes and a target threshold T, find the
// first x at which y crosses T, using linear interpolation between
// adjacent probes. Direction is auto-detected from y[0] vs y[last]:
//   - increasing series: first x with y ≥ T
//   - decreasing series: first x with y ≤ T
// If the threshold lies outside the observed [yMin..yMax] range, the
// breakpoint is reported as not crossed.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ProbePoint(double Input, double Output);

public sealed record BreakpointReport(
    int ProbeCount,
    double Threshold,
    bool Crossed,
    double BreakpointInput,
    double BreakpointOutput,
    string Direction,
    string Reason);

public static class BreakpointFinder
{
    private const string Ns = "VL.cog.breakpoint";

    public static BreakpointReport Find(IReadOnlyList<ProbePoint> probes, double threshold)
    {
        ArgumentNullException.ThrowIfNull(probes);
        if (double.IsNaN(threshold)) throw new ArgumentOutOfRangeException(nameof(threshold));
        if (probes.Count < 2) throw new ArgumentException("Need at least two probes.", nameof(probes));
        foreach (var p in probes)
            if (p is null) throw new ArgumentException("Probe is null.", nameof(probes));

        // Verify monotone in x.
        for (int i = 1; i < probes.Count; i++)
            if (probes[i].Input <= probes[i - 1].Input)
                throw new ArgumentException("Probes must be strictly increasing in input.", nameof(probes));

        bool increasing = probes[^1].Output >= probes[0].Output;
        string direction = increasing ? "increasing" : "decreasing";

        for (int i = 1; i < probes.Count; i++)
        {
            double y0 = probes[i - 1].Output;
            double y1 = probes[i].Output;
            bool crosses = increasing ? (y0 < threshold && y1 >= threshold)
                                      : (y0 > threshold && y1 <= threshold);
            if (!crosses) continue;

            double x0 = probes[i - 1].Input;
            double x1 = probes[i].Input;
            double dy = y1 - y0;
            double xStar = dy == 0 ? x0 : x0 + (threshold - y0) * (x1 - x0) / dy;

            return new BreakpointReport(
                ProbeCount: probes.Count,
                Threshold: threshold,
                Crossed: true,
                BreakpointInput: xStar,
                BreakpointOutput: threshold,
                Direction: direction,
                Reason: $"{Ns}: n={probes.Count}, dir={direction}; crossed at x={xStar:0.000} (threshold={threshold:0.000}).");
        }

        return new BreakpointReport(
            ProbeCount: probes.Count,
            Threshold: threshold,
            Crossed: false,
            BreakpointInput: double.NaN,
            BreakpointOutput: double.NaN,
            Direction: direction,
            Reason: $"{Ns}: n={probes.Count}, dir={direction}; threshold={threshold:0.000} not crossed.");
    }
}
