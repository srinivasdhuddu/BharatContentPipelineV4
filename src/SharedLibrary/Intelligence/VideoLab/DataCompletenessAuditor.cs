// ============================================================================
// DataCompletenessAuditor — Innovation 5.9bc
// ============================================================================
// 77TH FUSION. The COMPLETENESS axis. Given a set of records (each a
// (recordId, fieldName) presence claim) and a list of required field
// names, audit per-record and per-field coverage:
//   - per record: filled / required → completenessRatio.
//   - per field: records-present / total-records → fillRate.
//   - overall: filled / (records * required-fields).
//
// Reports any record below `minRatio` as a gap; per-field rows are
// ordered by lowest fill rate first.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record FieldClaim(string RecordId, string FieldName)
{
    public string RecordId { get; } = string.IsNullOrWhiteSpace(RecordId)
        ? throw new ArgumentException("RecordId required.", nameof(RecordId))
        : RecordId;
    public string FieldName { get; } = string.IsNullOrWhiteSpace(FieldName)
        ? throw new ArgumentException("FieldName required.", nameof(FieldName))
        : FieldName;
}

public sealed record RecordCompleteness(string RecordId, int Filled, int Required, double Ratio, IReadOnlyList<string> Missing);

public sealed record FieldFillRate(string FieldName, int Present, int Total, double FillRate);

public sealed record CompletenessReport(
    int RecordCount,
    int RequiredFieldCount,
    double OverallRatio,
    int GapCount,
    IReadOnlyList<RecordCompleteness> Records,
    IReadOnlyList<RecordCompleteness> Gaps,
    IReadOnlyList<FieldFillRate> Fields,
    string Reason);

public static class DataCompletenessAuditor
{
    private const string Ns = "VL.cog.completeness";

    public static CompletenessReport Audit(
        IEnumerable<string> recordIds,
        IEnumerable<string> requiredFields,
        IEnumerable<FieldClaim> claims,
        double minRatio = 1.0)
    {
        ArgumentNullException.ThrowIfNull(recordIds);
        ArgumentNullException.ThrowIfNull(requiredFields);
        ArgumentNullException.ThrowIfNull(claims);
        if (minRatio < 0 || minRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(minRatio), "minRatio must be in [0,1].");

        var recIds = new SortedSet<string>(recordIds, StringComparer.Ordinal);
        var fields = new SortedSet<string>(requiredFields, StringComparer.Ordinal);

        var present = new HashSet<(string rid, string field)>();
        foreach (var c in claims)
        {
            if (recIds.Contains(c.RecordId) && fields.Contains(c.FieldName))
                present.Add((c.RecordId, c.FieldName));
        }

        var recRows = new List<RecordCompleteness>();
        foreach (var rid in recIds)
        {
            var missing = fields.Where(f => !present.Contains((rid, f))).ToArray();
            int filled = fields.Count - missing.Length;
            double ratio = fields.Count == 0 ? 1.0 : (double)filled / fields.Count;
            recRows.Add(new RecordCompleteness(rid, filled, fields.Count, ratio, missing));
        }
        var gaps = recRows.Where(r => r.Ratio < minRatio).ToList();

        var fieldRows = fields
            .Select(f => new
            {
                f,
                presentCount = recIds.Count(r => present.Contains((r, f)))
            })
            .Select(x => new FieldFillRate(x.f, x.presentCount, recIds.Count,
                recIds.Count == 0 ? 1.0 : (double)x.presentCount / recIds.Count))
            .OrderBy(r => r.FillRate)
            .ThenBy(r => r.FieldName, StringComparer.Ordinal)
            .ToList();

        int total = recIds.Count * fields.Count;
        double overall = total == 0 ? 1.0 : (double)present.Count / total;

        string reason = $"{Ns}: audited {recIds.Count} record(s) x {fields.Count} field(s); overall={overall:F3}, gaps={gaps.Count} (minRatio={minRatio:F3}).";
        return new CompletenessReport(recIds.Count, fields.Count, overall, gaps.Count, recRows, gaps, fieldRows, reason);
    }
}
