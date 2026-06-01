using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Narrative.Perception;

/// <summary>
/// BNOS Phase I §2 — append-only ledger of predictions made while walking
/// a <see cref="Graph.NarrativeGraph"/>.
///
/// <para>
/// Pure / immutable. <see cref="Append(PredictionEntry)"/> returns a new
/// instance; the original is unchanged. No clock, no random, no IO.
/// </para>
/// <para>
/// Honours §I-2 (purity) and §I-3 (no content generation — only records
/// predictions a <see cref="DefaultPerceptionEngine"/> already made).
/// </para>
/// </summary>
public sealed class PredictionLedger
{
    public static readonly PredictionLedger Empty = new(ImmutableList<PredictionEntry>.Empty);

    private readonly ImmutableList<PredictionEntry> _entries;

    private PredictionLedger(ImmutableList<PredictionEntry> entries)
    {
        _entries = entries;
    }

    /// <summary>All entries in the order they were appended.</summary>
    public IReadOnlyList<PredictionEntry> Entries => _entries;

    /// <summary>Count of entries — equal to the number of predictions made.</summary>
    public int Count => _entries.Count;

    /// <summary>Returns a new ledger with <paramref name="entry"/> appended.</summary>
    public PredictionLedger Append(PredictionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new PredictionLedger(_entries.Add(entry));
    }
}
