// ============================================================================
// ThresholdLearner — Innovation 5.9bf
// ============================================================================
// 80TH FUSION. The THRESHOLD axis. Given labelled probes (score, label∈
// {0,1}), learn the decision threshold T* that maximises F1 over the
// candidate set {scores ∪ {scoreₘᵢₙ - ε}}. For each candidate threshold,
// classify as positive iff score ≥ T, then compute precision, recall,
// F1. Best by F1 desc, recall desc, threshold asc as tie-breakers.
//
//   precision = TP / (TP + FP)
//   recall    = TP / (TP + FN)
//   F1 = 2 * P * R / (P + R)   (0 if P+R=0)
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record LabelledProbe(double Score, int Label)
{
    public int Label { get; } = (Label != 0 && Label != 1)
        ? throw new ArgumentOutOfRangeException(nameof(Label), "Label must be 0 or 1.")
        : Label;
}

public sealed record ThresholdRow(double Threshold, int Tp, int Fp, int Fn, double Precision, double Recall, double F1);

public sealed record ThresholdReport(
    int ProbeCount,
    int PositiveCount,
    double BestThreshold,
    double BestF1,
    double BestPrecision,
    double BestRecall,
    IReadOnlyList<ThresholdRow> Rows,
    string Reason);

public static class ThresholdLearner
{
    private const string Ns = "VL.cog.threshold";

    public static ThresholdReport Learn(IEnumerable<LabelledProbe> probes)
    {
        ArgumentNullException.ThrowIfNull(probes);
        var arr = probes.ToArray();
        int positives = arr.Count(p => p.Label == 1);

        if (arr.Length == 0)
        {
            return new ThresholdReport(0, 0, double.NaN, 0, 0, 0,
                Array.Empty<ThresholdRow>(),
                $"{Ns}: empty probe set; no threshold learned.");
        }

        var candidates = new SortedSet<double>(arr.Select(p => p.Score));
        // include a sentinel below min to capture "predict all positive"
        candidates.Add(arr.Min(p => p.Score) - 1e-9);

        var rows = new List<ThresholdRow>(candidates.Count);
        foreach (var t in candidates)
        {
            int tp = 0, fp = 0, fn = 0;
            foreach (var p in arr)
            {
                bool predPos = p.Score >= t;
                if (predPos && p.Label == 1) tp++;
                else if (predPos && p.Label == 0) fp++;
                else if (!predPos && p.Label == 1) fn++;
            }
            double prec = (tp + fp) == 0 ? 0 : (double)tp / (tp + fp);
            double rec = (tp + fn) == 0 ? 0 : (double)tp / (tp + fn);
            double f1 = (prec + rec) == 0 ? 0 : 2 * prec * rec / (prec + rec);
            rows.Add(new ThresholdRow(t, tp, fp, fn, prec, rec, f1));
        }

        var best = rows
            .OrderByDescending(r => r.F1)
            .ThenByDescending(r => r.Recall)
            .ThenBy(r => r.Threshold)
            .First();

        string reason = $"{Ns}: scanned {rows.Count} threshold(s) over {arr.Length} probe(s); bestF1={best.F1:F4} at T={best.Threshold:F4} (positives={positives}).";
        return new ThresholdReport(arr.Length, positives, best.Threshold, best.F1, best.Precision, best.Recall, rows, reason);
    }
}
