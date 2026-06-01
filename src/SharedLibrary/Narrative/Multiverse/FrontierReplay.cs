using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Post-G5 — replays a Pareto self-correction history off the
/// audit table. Reads each row's diagnostic message via
/// <see cref="FrontierAuditPayload.TryParse"/> and projects a chronological
/// timeline of decisions.
///
/// <para>
/// Pure / no IO. Honours §I-3 — never derives content; only re-presents
/// what the loop already wrote through the single-writer.
/// </para>
/// </summary>
public static class FrontierReplay
{
    /// <summary>One audit row's parsed Pareto decision.</summary>
    public sealed record Entry(
        int IterationNumber,
        string Winner,
        double Weighted,
        IReadOnlyList<string> FrontierLabels,
        IReadOnlyList<string> DroppedLabels,
        string HumanDescription);

    /// <summary>Aggregate view across all parseable rows for a plan.</summary>
    public sealed record Summary(
        int TotalRows,
        int ParsedRows,
        int SkippedRows,
        IReadOnlyDictionary<string, int> WinsByMutator,
        double AverageFrontierSize,
        double AverageDroppedCount,
        double AverageWeighted,
        IReadOnlyList<Entry> Timeline);

    /// <summary>
    /// Replays an ordered audit row list. Rows whose diagnostic message
    /// does not parse as a <c>frontier:v1</c> payload are silently skipped
    /// (back-compat with rows written by <c>DefaultSelfCorrectionLoop</c>).
    /// </summary>
    public static Summary Replay(IReadOnlyList<(int IterationNumber, string? DiagnosticMessage)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var timeline = new List<Entry>(rows.Count);
        var wins = new Dictionary<string, int>(StringComparer.Ordinal);
        double frontierSum = 0, droppedSum = 0, weightedSum = 0;

        foreach (var r in rows.OrderBy(r => r.IterationNumber))
        {
            if (!FrontierAuditPayload.TryParse(r.DiagnosticMessage, out var payload, out var human) || payload is null)
                continue;

            var frontierLabels = payload.frontier.Select(f => f.m).ToArray();
            var entry = new Entry(
                IterationNumber: r.IterationNumber,
                Winner: payload.winner,
                Weighted: payload.weighted,
                FrontierLabels: frontierLabels,
                DroppedLabels: payload.dropped,
                HumanDescription: human);

            timeline.Add(entry);
            wins[payload.winner] = wins.TryGetValue(payload.winner, out var c) ? c + 1 : 1;
            frontierSum += frontierLabels.Length;
            droppedSum += payload.dropped.Count;
            weightedSum += payload.weighted;
        }

        var parsed = timeline.Count;
        return new Summary(
            TotalRows:           rows.Count,
            ParsedRows:          parsed,
            SkippedRows:         rows.Count - parsed,
            WinsByMutator:       wins,
            AverageFrontierSize: parsed == 0 ? 0d : frontierSum  / parsed,
            AverageDroppedCount: parsed == 0 ? 0d : droppedSum   / parsed,
            AverageWeighted:     parsed == 0 ? 0d : weightedSum  / parsed,
            Timeline:            timeline);
    }
}
