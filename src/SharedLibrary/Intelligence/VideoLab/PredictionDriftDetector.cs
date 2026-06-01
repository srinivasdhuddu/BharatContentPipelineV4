using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DriftDetectionReport(
    int ReferenceCount,
    int CurrentCount,
    double KsStatistic,
    double Threshold,
    bool Drifted,
    double ReferenceMean,
    double CurrentMean,
    double MeanShift,
    string Reason);

public static class PredictionDriftDetector
{
    private const string Ns = "VL.cog.drift";

    public static DriftDetectionReport Detect(
        IEnumerable<double> reference,
        IEnumerable<double> current,
        double threshold = 0.2)
    {
        if (reference is null) throw new ArgumentNullException(nameof(reference));
        if (current is null) throw new ArgumentNullException(nameof(current));
        if (double.IsNaN(threshold) || double.IsInfinity(threshold) || threshold <= 0 || threshold > 1)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be in (0,1].");

        var refArr = reference.ToArray();
        var curArr = current.ToArray();
        if (refArr.Length == 0 || curArr.Length == 0)
            throw new ArgumentException("Both reference and current must be non-empty.");
        foreach (var v in refArr.Concat(curArr))
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new ArgumentException("Values must be finite.");
        }

        var refSorted = refArr.OrderBy(v => v).ToArray();
        var curSorted = curArr.OrderBy(v => v).ToArray();

        // Compute KS statistic via merged-grid sweep.
        int i = 0, j = 0;
        double maxDiff = 0;
        while (i < refSorted.Length && j < curSorted.Length)
        {
            double v;
            if (refSorted[i] <= curSorted[j])
            {
                v = refSorted[i];
                i++;
            }
            else
            {
                v = curSorted[j];
                j++;
            }
            // CDFs evaluated as (#elements <= v) / N
            double cdfR = (double)CountLeq(refSorted, v) / refSorted.Length;
            double cdfC = (double)CountLeq(curSorted, v) / curSorted.Length;
            double diff = Math.Abs(cdfR - cdfC);
            if (diff > maxDiff) maxDiff = diff;
        }
        // Final tail point at max(v)
        double tail = Math.Max(refSorted[^1], curSorted[^1]);
        double cdfRtail = (double)CountLeq(refSorted, tail) / refSorted.Length;
        double cdfCtail = (double)CountLeq(curSorted, tail) / curSorted.Length;
        double diffTail = Math.Abs(cdfRtail - cdfCtail);
        if (diffTail > maxDiff) maxDiff = diffTail;

        double refMean = refArr.Average();
        double curMean = curArr.Average();
        double shift = curMean - refMean;
        bool drifted = maxDiff > threshold;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} ref={1} cur={2} ks={3:F4} k={4:F4} drift={5} refMean={6:F4} curMean={7:F4} shift={8:F4}",
            Ns, refArr.Length, curArr.Length, maxDiff, threshold, drifted, refMean, curMean, shift);

        return new DriftDetectionReport(
            refArr.Length, curArr.Length, maxDiff, threshold, drifted,
            refMean, curMean, shift, reason);
    }

    private static int CountLeq(double[] sorted, double v)
    {
        int lo = 0, hi = sorted.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (sorted[mid] <= v) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }
}
