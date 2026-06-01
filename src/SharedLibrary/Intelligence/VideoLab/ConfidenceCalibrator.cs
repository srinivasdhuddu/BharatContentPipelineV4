// ============================================================================
// ConfidenceCalibrator — Innovation 5.9ba
// ============================================================================
// 75TH FUSION. The CALIBRATION axis. Given a set of probes each with a
// predicted probability ∈[0,1] and an observed binary outcome (0/1),
// project reliability bins and the Expected Calibration Error (ECE).
//
// Bin k spans [k/B, (k+1)/B). For each non-empty bin:
//   conf_k = mean predicted, obs_k = mean observed, gap_k = obs_k - conf_k.
//   ECE = Σ_k (n_k / N) * |gap_k|.
// Predictions of exactly 1.0 are placed in the last bin.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CalibrationProbe(double Predicted, int Observed)
{
    public double Predicted { get; } = (Predicted < 0 || Predicted > 1)
        ? throw new ArgumentOutOfRangeException(nameof(Predicted), "Predicted must be in [0,1].")
        : Predicted;
    public int Observed { get; } = (Observed != 0 && Observed != 1)
        ? throw new ArgumentOutOfRangeException(nameof(Observed), "Observed must be 0 or 1.")
        : Observed;
}

public sealed record ReliabilityBin(int Index, double LowerEdge, double UpperEdge, int Count, double MeanPredicted, double MeanObserved, double Gap);

public sealed record CalibrationReport(
    int ProbeCount,
    int BinCount,
    double ExpectedCalibrationError,
    double MeanPredicted,
    double MeanObserved,
    IReadOnlyList<ReliabilityBin> Bins,
    string Reason);

public static class ConfidenceCalibrator
{
    private const string Ns = "VL.cog.calibrate";

    public static CalibrationReport Calibrate(IEnumerable<CalibrationProbe> probes, int binCount = 10)
    {
        ArgumentNullException.ThrowIfNull(probes);
        if (binCount < 1)
            throw new ArgumentOutOfRangeException(nameof(binCount), "BinCount must be >= 1.");

        var arr = probes.ToArray();
        var sumPred = new double[binCount];
        var sumObs = new double[binCount];
        var counts = new int[binCount];

        foreach (var p in arr)
        {
            int idx = p.Predicted >= 1.0 ? binCount - 1 : (int)Math.Floor(p.Predicted * binCount);
            if (idx < 0) idx = 0;
            sumPred[idx] += p.Predicted;
            sumObs[idx] += p.Observed;
            counts[idx]++;
        }

        var bins = new List<ReliabilityBin>(binCount);
        double ece = 0;
        int n = arr.Length;
        for (int i = 0; i < binCount; i++)
        {
            if (counts[i] == 0) continue;
            double conf = sumPred[i] / counts[i];
            double obs = sumObs[i] / counts[i];
            double gap = obs - conf;
            ece += (double)counts[i] / Math.Max(1, n) * Math.Abs(gap);
            bins.Add(new ReliabilityBin(i, (double)i / binCount, (double)(i + 1) / binCount,
                counts[i], conf, obs, gap));
        }

        double meanPred = n == 0 ? 0 : arr.Average(p => p.Predicted);
        double meanObs = n == 0 ? 0 : arr.Average(p => (double)p.Observed);

        string reason = $"{Ns}: {n} probe(s) over {binCount} bin(s); ECE={ece:F4}, meanPred={meanPred:F3}, meanObs={meanObs:F3}.";
        return new CalibrationReport(n, bins.Count, ece, meanPred, meanObs, bins, reason);
    }
}
