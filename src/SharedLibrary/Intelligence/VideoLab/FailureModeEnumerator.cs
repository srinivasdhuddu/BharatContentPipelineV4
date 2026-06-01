// ============================================================================
// FailureModeEnumerator — Innovation 5.9bm
// ============================================================================
// 87TH FUSION. The FAILURE-MODE axis. Given a list of candidate failure
// modes, each carrying severity (1..10), occurrence (1..10) and
// detection (1..10), project an FMEA Risk Priority Number ranking:
//
//   RPN = Severity × Occurrence × Detection      (range 1..1000)
//
// Higher RPN ⇒ higher risk. Reports rows ordered by RPN desc with
// stable tie-break by Mode name asc, plus aggregate stats (top RPN,
// median RPN, count above caller-supplied threshold).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FailureMode(string Mode, int Severity, int Occurrence, int Detection)
{
    public string Mode { get; } = Validate(Mode, Severity, Occurrence, Detection);

    private static string Validate(string mode, int s, int o, int d)
    {
        if (string.IsNullOrWhiteSpace(mode))
            throw new ArgumentException("Mode required.", nameof(mode));
        if (s < 1 || s > 10)
            throw new ArgumentOutOfRangeException(nameof(s), "Severity must be in 1..10.");
        if (o < 1 || o > 10)
            throw new ArgumentOutOfRangeException(nameof(o), "Occurrence must be in 1..10.");
        if (d < 1 || d > 10)
            throw new ArgumentOutOfRangeException(nameof(d), "Detection must be in 1..10.");
        return mode;
    }
}

public sealed record FailureRow(string Mode, int Severity, int Occurrence, int Detection, int Rpn, int Rank);

public sealed record FailureModeReport(
    int ModeCount,
    int TopRpn,
    string? TopMode,
    double MedianRpn,
    int AboveThresholdCount,
    int Threshold,
    IReadOnlyList<FailureRow> Rows,
    string Reason);

public static class FailureModeEnumerator
{
    private const string Ns = "VL.cog.failuremode";

    public static FailureModeReport Enumerate(IEnumerable<FailureMode> modes, int threshold = 100)
    {
        ArgumentNullException.ThrowIfNull(modes);
        if (threshold < 0)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Threshold must be >= 0.");

        var arr = modes.ToArray();
        if (arr.Length == 0)
        {
            return new FailureModeReport(0, 0, null, 0, 0, threshold,
                Array.Empty<FailureRow>(),
                $"{Ns}: empty mode set; nothing to rank.");
        }

        var ranked = arr
            .Select(m => new { m.Mode, m.Severity, m.Occurrence, m.Detection, Rpn = m.Severity * m.Occurrence * m.Detection })
            .OrderByDescending(x => x.Rpn)
            .ThenBy(x => x.Mode, StringComparer.Ordinal)
            .Select((x, i) => new FailureRow(x.Mode, x.Severity, x.Occurrence, x.Detection, x.Rpn, i + 1))
            .ToList();

        var sortedRpns = ranked.Select(r => r.Rpn).OrderBy(v => v).ToArray();
        double median = sortedRpns.Length % 2 == 1
            ? sortedRpns[sortedRpns.Length / 2]
            : (sortedRpns[sortedRpns.Length / 2 - 1] + sortedRpns[sortedRpns.Length / 2]) / 2.0;

        int above = ranked.Count(r => r.Rpn >= threshold);
        int top = ranked[0].Rpn;
        string topMode = ranked[0].Mode;

        string reason = $"{Ns}: {arr.Length} mode(s); top {topMode} at RPN={top}, median={median:F1}, {above} >= threshold {threshold}.";
        return new FailureModeReport(arr.Length, top, topMode, median, above, threshold, ranked, reason);
    }
}
