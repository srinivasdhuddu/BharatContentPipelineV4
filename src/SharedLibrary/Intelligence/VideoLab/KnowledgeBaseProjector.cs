// ============================================================================
// KnowledgeBaseProjector — Innovation 5.9ab
// ============================================================================
// 50TH FUSION. The KNOWLEDGE-COVERAGE axis. Given knowledge-base
// entries — each with a topic, the day index it was last updated, and
// reference count — and the current day index plus a staleness
// horizon, classify each entry as Fresh, Aging, or Stale and project
// coverage = 1 - StaleCount/Total. Aging is the band [horizon/2 .. horizon).
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KnowledgeEntry(string Topic, int LastUpdatedDayIndex, int ReferenceCount)
{
    public int LastUpdatedDayIndex { get; init; } = LastUpdatedDayIndex >= 0
        ? LastUpdatedDayIndex
        : throw new ArgumentOutOfRangeException(nameof(LastUpdatedDayIndex));

    public int ReferenceCount { get; init; } = ReferenceCount >= 0
        ? ReferenceCount
        : throw new ArgumentOutOfRangeException(nameof(ReferenceCount));
}

public sealed record CoveragePolicy(int CurrentDayIndex, int StalenessHorizonDays = 30)
{
    public int CurrentDayIndex { get; init; } = CurrentDayIndex >= 0
        ? CurrentDayIndex
        : throw new ArgumentOutOfRangeException(nameof(CurrentDayIndex));

    public int StalenessHorizonDays { get; init; } = StalenessHorizonDays >= 1
        ? StalenessHorizonDays
        : throw new ArgumentOutOfRangeException(nameof(StalenessHorizonDays));
}

public enum KnowledgeStatus { Fresh, Aging, Stale }

public sealed record KnowledgeRow(
    string Topic,
    int AgeDays,
    int ReferenceCount,
    KnowledgeStatus Status);

public sealed record KnowledgeCoverageReport(
    IReadOnlyList<KnowledgeRow> Rows,
    int FreshCount,
    int AgingCount,
    int StaleCount,
    double Coverage,
    string Reason,
    CoveragePolicy AppliedPolicy);

public static class KnowledgeBaseProjector
{
    private const string Ns = "VL.cog.knowledge";

    public static KnowledgeCoverageReport Project(
        IReadOnlyList<KnowledgeEntry> entries,
        CoveragePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(policy);

        int horizon = policy.StalenessHorizonDays;
        int agingFloor = horizon / 2;

        var rows = new List<KnowledgeRow>(entries.Count);
        int fresh = 0, aging = 0, stale = 0;

        foreach (var e in entries)
        {
            if (e is null) throw new ArgumentException("Entry is null.", nameof(entries));
            int age = policy.CurrentDayIndex - e.LastUpdatedDayIndex;
            if (age < 0) age = 0;

            KnowledgeStatus status;
            if (age >= horizon) { status = KnowledgeStatus.Stale; stale++; }
            else if (age >= agingFloor) { status = KnowledgeStatus.Aging; aging++; }
            else { status = KnowledgeStatus.Fresh; fresh++; }

            rows.Add(new KnowledgeRow(e.Topic ?? string.Empty, age, e.ReferenceCount, status));
        }

        var ordered = rows
            .OrderBy(r => (int)r.Status)
            .ThenByDescending(r => r.AgeDays)
            .ThenByDescending(r => r.ReferenceCount)
            .ThenBy(r => r.Topic, StringComparer.Ordinal)
            .ToArray();

        double coverage = entries.Count == 0 ? 1.0 : 1.0 - (double)stale / entries.Count;

        return new KnowledgeCoverageReport(
            Rows: ordered,
            FreshCount: fresh,
            AgingCount: aging,
            StaleCount: stale,
            Coverage: coverage,
            Reason: $"{Ns}: {entries.Count} entry/entries; fresh={fresh}, aging={aging}, stale={stale}; coverage={coverage:0.000}.",
            AppliedPolicy: policy);
    }
}
