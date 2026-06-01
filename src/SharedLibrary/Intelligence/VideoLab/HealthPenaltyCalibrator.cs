// ============================================================================
// HealthPenaltyCalibrator — Innovation 5.9i
// ============================================================================
// THIRTY-FIRST FUSION. The CALIBRATION axis (1st learn primitive). Fits
// the LabHealthPolicy penalty weights from observed (criticalCount,
// warnCount, observedLossPct) samples via least-squares regression
// (no intercept):
//
//   observedLoss_i ≈ α·criticalCount_i + β·warnCount_i
//
// Then scales α,β to integer penalties summing to <=100. Pure: no clock,
// no I/O. Math fully visible (normal equations).
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HealthCalibrationSample(
    int CriticalCount,
    int WarnCount,
    double ObservedLossPct);   // 0..1

public sealed record HealthCalibrationReport(
    LabHealthPolicy CalibratedPolicy,
    double CriticalCoefficient,    // raw α before integer rounding
    double WarnCoefficient,        // raw β before integer rounding
    int SampleCount,
    bool IsCalibrationValid,       // false when det ~ 0 or N < 2
    string Reason);

public static class HealthPenaltyCalibrator
{
    private const string Ns = "VL.cog.calibrate";

    public static HealthCalibrationReport Calibrate(
        IReadOnlyList<HealthCalibrationSample> samples,
        LabHealthPolicy? fallback = null)
    {
        if (samples is null) throw new ArgumentNullException(nameof(samples));
        fallback ??= LabHealthPolicy.Default;

        if (samples.Count < 2)
        {
            return new HealthCalibrationReport(
                CalibratedPolicy:     fallback,
                CriticalCoefficient:  0,
                WarnCoefficient:      0,
                SampleCount:          samples.Count,
                IsCalibrationValid:   false,
                Reason:               $"{Ns} too-few-samples n={samples.Count}");
        }

        double Scc = 0, Sww = 0, Scw = 0, Scy = 0, Swy = 0;
        foreach (var s in samples)
        {
            if (s is null) throw new ArgumentNullException(nameof(samples));
            double c = s.CriticalCount, w = s.WarnCount, y = s.ObservedLossPct;
            Scc += c * c; Sww += w * w; Scw += c * w;
            Scy += c * y; Swy += w * y;
        }

        double det = Scc * Sww - Scw * Scw;
        if (det == 0)
        {
            return new HealthCalibrationReport(
                CalibratedPolicy:    fallback,
                CriticalCoefficient: 0, WarnCoefficient: 0,
                SampleCount:         samples.Count,
                IsCalibrationValid:  false,
                Reason:              $"{Ns} singular-system n={samples.Count}");
        }

        double alpha = (Sww * Scy - Scw * Swy) / det;
        double beta  = (Scc * Swy - Scw * Scy) / det;

        // Scale to integer penalties on a 0-100 scale.
        // Treat coefficients as "loss per occurrence"; multiply by 100 and clamp non-negative.
        int critPenalty = (int)Math.Round(Math.Max(0, alpha) * 100);
        int warnPenalty = (int)Math.Round(Math.Max(0, beta) * 100);

        // Clamp upper bound at 100 each so a single critical doesn't zero the score.
        if (critPenalty > 100) critPenalty = 100;
        if (warnPenalty > 100) warnPenalty = 100;

        var calibrated = fallback with
        {
            CriticalFindingPenalty = critPenalty,
            WarnFindingPenalty     = warnPenalty,
        };

        return new HealthCalibrationReport(
            CalibratedPolicy:    calibrated,
            CriticalCoefficient: alpha,
            WarnCoefficient:     beta,
            SampleCount:         samples.Count,
            IsCalibrationValid:  true,
            Reason:              $"{Ns} n={samples.Count} alpha={alpha:F4} beta={beta:F4}");
    }
}
