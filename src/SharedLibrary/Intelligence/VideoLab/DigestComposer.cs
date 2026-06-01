// ============================================================================
// DigestComposer — Innovation 5.9ac
// ============================================================================
// 51ST FUSION. The DIGEST-COMPOSITION axis. Given a list of digest
// items — each tagged with an axis (calibration, causal, cost,
// resilience, knowledge, ...) and a severity in [0..1] — group by
// axis, count items per axis, compute the per-axis max severity, and
// project an operator-facing daily digest. Axes ordered by max
// severity desc then axis name asc.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DigestItem(string Axis, string Headline, double Severity)
{
    public double Severity { get; init; } = Severity is >= 0 and <= 1
        ? Severity
        : throw new ArgumentOutOfRangeException(nameof(Severity));
}

public sealed record DigestSection(
    string Axis,
    int ItemCount,
    double MaxSeverity,
    IReadOnlyList<DigestItem> Items);

public sealed record DigestReport(
    IReadOnlyList<DigestSection> Sections,
    int SectionCount,
    int TotalItems,
    double OverallMaxSeverity,
    string Reason);

public static class DigestComposer
{
    private const string Ns = "VL.cog.digest";

    public static DigestReport Compose(IReadOnlyList<DigestItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            return new DigestReport(
                Sections: Array.Empty<DigestSection>(),
                SectionCount: 0,
                TotalItems: 0,
                OverallMaxSeverity: 0,
                Reason: $"{Ns}: empty digest.");
        }

        foreach (var it in items)
            if (it is null) throw new ArgumentException("Item is null.", nameof(items));

        var grouped = items
            .GroupBy(i => i.Axis ?? string.Empty, StringComparer.Ordinal)
            .Select(g =>
            {
                var ordered = g
                    .OrderByDescending(i => i.Severity)
                    .ThenBy(i => i.Headline ?? string.Empty, StringComparer.Ordinal)
                    .ToArray();
                return new DigestSection(g.Key, ordered.Length, ordered.Max(i => i.Severity), ordered);
            })
            .OrderByDescending(s => s.MaxSeverity)
            .ThenBy(s => s.Axis, StringComparer.Ordinal)
            .ToArray();

        var overall = grouped.Max(s => s.MaxSeverity);

        return new DigestReport(
            Sections: grouped,
            SectionCount: grouped.Length,
            TotalItems: items.Count,
            OverallMaxSeverity: overall,
            Reason: $"{Ns}: {grouped.Length} axis section(s) over {items.Count} item(s); maxSeverity={overall:0.000}.");
    }
}
