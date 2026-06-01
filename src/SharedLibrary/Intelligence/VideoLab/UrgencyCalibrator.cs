// ============================================================================
// UrgencyCalibrator — Innovation 5.9j
// ============================================================================
// THIRTY-SECOND FUSION. The URGENCY-CALIBRATION axis. Given a history of
// recommendation evidence counts, picks data-driven cut-offs at the
// p33 and p66 percentiles. Below p33 -> Advisory, between -> Recommended,
// above p66 -> Urgent.
//
// Pure: no clock, no I/O. Deterministic.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record UrgencyCalibrationReport(
    int RecommendedThreshold,    // EvidenceCount >= this -> at least Recommended
    int UrgentThreshold,         // EvidenceCount >= this -> Urgent
    int SampleCount,
    bool IsCalibrationValid,
    string Reason);

public static class UrgencyCalibrator
{
    private const string Ns = "VL.cog.urgency-cal";

    public static UrgencyCalibrationReport Calibrate(IReadOnlyList<int> evidenceCounts)
    {
        if (evidenceCounts is null) throw new ArgumentNullException(nameof(evidenceCounts));
        foreach (var e in evidenceCounts)
            if (e < 0) throw new ArgumentOutOfRangeException(nameof(evidenceCounts), "evidence count must be >= 0");

        if (evidenceCounts.Count < 3)
        {
            return new UrgencyCalibrationReport(
                RecommendedThreshold: 1,
                UrgentThreshold:      2,
                SampleCount:          evidenceCounts.Count,
                IsCalibrationValid:   false,
                Reason:               $"{Ns} too-few-samples n={evidenceCounts.Count}");
        }

        var sorted = evidenceCounts.ToArray();
        Array.Sort(sorted);

        int p33 = sorted[(int)Math.Floor((sorted.Length - 1) * 0.33)];
        int p66 = sorted[(int)Math.Floor((sorted.Length - 1) * 0.66)];

        // Recommended threshold is exclusive of the bottom tier, so strictly above p33.
        int recommendedThreshold = Math.Max(1, p33 + 1);
        int urgentThreshold      = Math.Max(recommendedThreshold + 1, p66 + 1);

        return new UrgencyCalibrationReport(
            RecommendedThreshold: recommendedThreshold,
            UrgentThreshold:      urgentThreshold,
            SampleCount:          sorted.Length,
            IsCalibrationValid:   true,
            Reason:               $"{Ns} n={sorted.Length} p33={p33} p66={p66}");
    }

    /// <summary>Apply calibrated thresholds to a single evidence count.</summary>
    public static RecommendationUrgency Bucket(int evidenceCount, UrgencyCalibrationReport calibration)
    {
        if (calibration is null) throw new ArgumentNullException(nameof(calibration));
        if (evidenceCount >= calibration.UrgentThreshold)      return RecommendationUrgency.Urgent;
        if (evidenceCount >= calibration.RecommendedThreshold) return RecommendationUrgency.Recommended;
        return RecommendationUrgency.Advisory;
    }
}
