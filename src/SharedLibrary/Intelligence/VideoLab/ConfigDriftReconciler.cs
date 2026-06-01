// ============================================================================
// ConfigDriftReconciler — Innovation 5.9bh
// ============================================================================
// 82ND FUSION. The CONFIG-DRIFT axis. Given a baseline configuration
// (key→value map) and a live configuration (same shape), project the
// drift report: added (live-only), removed (baseline-only), and changed
// (both, but values differ). Each diff carries a severity classification:
//   - "removed" or "added" → "high"
//   - "changed" → "medium"
//
// Reports counts, ordered diff rows (severity desc, then key asc), and
// an overall "drift ratio" = changedKeys / baselineKeys (0 when empty).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DriftEntry(string Key, string Kind, string Severity, string? BaselineValue, string? LiveValue);

public sealed record ConfigDriftReport(
    int BaselineCount,
    int LiveCount,
    int AddedCount,
    int RemovedCount,
    int ChangedCount,
    double DriftRatio,
    IReadOnlyList<DriftEntry> Diffs,
    string Reason);

public static class ConfigDriftReconciler
{
    private const string Ns = "VL.cog.configdrift";
    private static readonly Dictionary<string, int> SeverityRank = new(StringComparer.Ordinal)
    {
        ["high"] = 0,
        ["medium"] = 1,
        ["low"] = 2,
    };

    public static ConfigDriftReport Reconcile(
        IReadOnlyDictionary<string, string> baseline,
        IReadOnlyDictionary<string, string> live)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(live);

        var diffs = new List<DriftEntry>();
        int added = 0, removed = 0, changed = 0;

        foreach (var kv in baseline)
        {
            if (!live.TryGetValue(kv.Key, out var liveVal))
            {
                diffs.Add(new DriftEntry(kv.Key, "removed", "high", kv.Value, null));
                removed++;
            }
            else if (!string.Equals(kv.Value, liveVal, StringComparison.Ordinal))
            {
                diffs.Add(new DriftEntry(kv.Key, "changed", "medium", kv.Value, liveVal));
                changed++;
            }
        }
        foreach (var kv in live)
        {
            if (!baseline.ContainsKey(kv.Key))
            {
                diffs.Add(new DriftEntry(kv.Key, "added", "high", null, kv.Value));
                added++;
            }
        }

        var ordered = diffs
            .OrderBy(d => SeverityRank.TryGetValue(d.Severity, out var r) ? r : int.MaxValue)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        double driftRatio = baseline.Count == 0 ? 0 : (double)(removed + changed) / baseline.Count;

        string reason = $"{Ns}: baseline={baseline.Count}, live={live.Count}; added={added}, removed={removed}, changed={changed}; driftRatio={driftRatio:F3}.";
        return new ConfigDriftReport(baseline.Count, live.Count, added, removed, changed, driftRatio, ordered, reason);
    }
}
