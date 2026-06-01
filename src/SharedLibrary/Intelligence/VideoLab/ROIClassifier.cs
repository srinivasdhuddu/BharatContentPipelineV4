// ============================================================================
// ROIClassifier — Innovation 5.9t
// ============================================================================
// 42ND FUSION. The RETURN-ON-INVESTMENT axis. Given a candidate change
// with `expectedValue` and `expectedCostMs`, classify it into one of
// four ROI buckets driven by a tunable policy:
//
//   Skip       — value <= 0 (no upside).
//   Tentative  — 0 < ratio < TentativeMin
//   Standard   — TentativeMin <= ratio < HighMin
//   HighROI    — ratio >= HighMin
//
// Free changes (cost <= 0) with positive value are always HighROI.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;

namespace SharedLibrary.Intelligence.VideoLab;

public enum RoiBucket
{
    Skip = 0,
    Tentative = 1,
    Standard = 2,
    HighROI = 3,
}

public sealed record RoiPolicy(
    double TentativeMinRatio = 0.001,  // value-per-cost-ms
    double HighMinRatio = 0.01)
{
    public static RoiPolicy Default { get; } = new();

    public double TentativeMinRatio { get; init; } = TentativeMinRatio > 0
        ? TentativeMinRatio
        : throw new ArgumentOutOfRangeException(nameof(TentativeMinRatio));

    public double HighMinRatio { get; init; } = HighMinRatio > TentativeMinRatio
        ? HighMinRatio
        : throw new ArgumentOutOfRangeException(nameof(HighMinRatio));
}

public sealed record RoiReport(
    RoiBucket Bucket,
    double ExpectedValue,
    long ExpectedCostMs,
    double ValuePerCostMs,
    string Reason,
    RoiPolicy AppliedPolicy);

public static class ROIClassifier
{
    private const string Ns = "VL.cog.roi";

    public static RoiReport Classify(double expectedValue, long expectedCostMs, RoiPolicy? policy = null)
    {
        if (expectedCostMs < 0) throw new ArgumentOutOfRangeException(nameof(expectedCostMs));
        if (double.IsNaN(expectedValue)) throw new ArgumentOutOfRangeException(nameof(expectedValue));
        var p = policy ?? RoiPolicy.Default;

        if (expectedValue <= 0)
        {
            return new RoiReport(
                Bucket: RoiBucket.Skip,
                ExpectedValue: expectedValue,
                ExpectedCostMs: expectedCostMs,
                ValuePerCostMs: 0,
                Reason: $"{Ns}: skip; non-positive value.",
                AppliedPolicy: p);
        }

        if (expectedCostMs == 0)
        {
            return new RoiReport(
                Bucket: RoiBucket.HighROI,
                ExpectedValue: expectedValue,
                ExpectedCostMs: 0,
                ValuePerCostMs: 0,
                Reason: $"{Ns}: free change; HighROI.",
                AppliedPolicy: p);
        }

        var ratio = expectedValue / expectedCostMs;
        var bucket = ratio >= p.HighMinRatio
            ? RoiBucket.HighROI
            : ratio >= p.TentativeMinRatio
                ? RoiBucket.Standard
                : RoiBucket.Tentative;

        return new RoiReport(
            Bucket: bucket,
            ExpectedValue: expectedValue,
            ExpectedCostMs: expectedCostMs,
            ValuePerCostMs: ratio,
            Reason: $"{Ns}: ratio={ratio:0.000000} -> {bucket}.",
            AppliedPolicy: p);
    }
}
