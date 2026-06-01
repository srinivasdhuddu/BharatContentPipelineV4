using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Threading;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>
/// BNOS Post-G5 — observability surface for the Pareto-Bounded Multiverse loop.
///
/// <para>
/// Two layers:
/// <list type="bullet">
///   <item>OpenTelemetry <see cref="Meter"/> instruments — counters / histograms
///         consumable by the OTel collector (production pipeline).</item>
///   <item>In-process snapshot store — a thread-safe rolling tally exposed via
///         the diagnostics endpoint for the Cinematic IDE soak panel.</item>
/// </list>
/// </para>
/// <para>
/// Pure / no IO / lock-free reads (§I-2 honoured: <see cref="MultiverseTelemetry"/>
/// itself does not perform IO; it only records what callers hand it).
/// </para>
/// </summary>
public static class MultiverseTelemetry
{
    public const string MeterName = "bharat.narrative.multiverse";

    public static readonly Meter Meter = new(MeterName, "1.0.0");

    /// <summary>Counter — total Pareto invocations (one per <c>CorrectAsync</c> mutation apply).</summary>
    public static readonly Counter<long> Invocations =
        Meter.CreateCounter<long>(
            name: "bharat.multiverse.invocations",
            unit: "{calls}",
            description: "Pareto-bounded self-correction loop invocations that produced a mutation.");

    /// <summary>Counter — total variants generated across all invocations.</summary>
    public static readonly Counter<long> VariantsGenerated =
        Meter.CreateCounter<long>(
            name: "bharat.multiverse.variants.generated",
            unit: "{variants}",
            description: "Total variants produced by the graph variant generator.");

    /// <summary>Counter — total variants that survived Pareto domination.</summary>
    public static readonly Counter<long> FrontierVariants =
        Meter.CreateCounter<long>(
            name: "bharat.multiverse.frontier.size",
            unit: "{variants}",
            description: "Total non-dominated variants surviving the Pareto frontier filter.");

    /// <summary>Counter — total dominated variants dropped before the weighted pick.</summary>
    public static readonly Counter<long> DroppedDominated =
        Meter.CreateCounter<long>(
            name: "bharat.multiverse.dropped.dominated",
            unit: "{variants}",
            description: "Variants dropped because another variant strictly dominated them.");

    /// <summary>Counter — wins per mutator label (tagged <c>mutator</c>).</summary>
    public static readonly Counter<long> WinsByMutator =
        Meter.CreateCounter<long>(
            name: "bharat.multiverse.wins.by_mutator",
            unit: "{wins}",
            description: "Pareto winner count, tagged by mutator label.");

    /// <summary>Histogram — weighted score of the Pareto winner.</summary>
    public static readonly Histogram<double> WinnerWeightedScore =
        Meter.CreateHistogram<double>(
            name: "bharat.multiverse.winner.weighted",
            unit: "{score}",
            description: "Weighted composite score [0,1] of the Pareto-selected variant.");

    // ── In-process snapshot store ────────────────────────────────────────────

    private static long _invocations;
    private static long _variantsGenerated;
    private static long _frontierTotal;
    private static long _droppedDominated;
    private static double _winnerScoreSum;
    private static readonly object _winsLock = new();
    private static readonly Dictionary<string, long> _winsByMutator = new(StringComparer.Ordinal);

    /// <summary>
    /// Records one Pareto-bounded outcome. Called by
    /// <see cref="MultiverseTelemetry"/> consumers immediately after
    /// <see cref="ParetoSelector.Select"/> completes, **before** any IO so a
    /// later writer failure does not skew the rolling counts.
    /// </summary>
    public static void Record(
        int variantsGenerated,
        int frontierSize,
        string winnerMutatorLabel,
        double winnerWeightedScore)
    {
        Interlocked.Increment(ref _invocations);
        Interlocked.Add(ref _variantsGenerated, variantsGenerated);
        Interlocked.Add(ref _frontierTotal, frontierSize);
        Interlocked.Add(ref _droppedDominated, variantsGenerated - frontierSize);

        // Atomic add for double — CAS loop.
        double initial, computed;
        do
        {
            initial = _winnerScoreSum;
            computed = initial + winnerWeightedScore;
        } while (Interlocked.CompareExchange(ref _winnerScoreSum, computed, initial) != initial);

        lock (_winsLock)
        {
            _winsByMutator.TryGetValue(winnerMutatorLabel, out var prior);
            _winsByMutator[winnerMutatorLabel] = prior + 1;
        }

        // OTel side-channel.
        Invocations.Add(1);
        VariantsGenerated.Add(variantsGenerated);
        FrontierVariants.Add(frontierSize);
        DroppedDominated.Add(variantsGenerated - frontierSize);
        WinsByMutator.Add(1, new KeyValuePair<string, object?>("mutator", winnerMutatorLabel));
        WinnerWeightedScore.Record(winnerWeightedScore);
    }

    /// <summary>
    /// Returns a point-in-time snapshot of the rolling counters. Cheap; safe
    /// to call from a controller. The snapshot is a copy — callers cannot
    /// mutate live state.
    /// </summary>
    public static MultiverseTelemetrySnapshot Snapshot()
    {
        var inv  = Interlocked.Read(ref _invocations);
        var vg   = Interlocked.Read(ref _variantsGenerated);
        var fr   = Interlocked.Read(ref _frontierTotal);
        var drop = Interlocked.Read(ref _droppedDominated);
        var sum  = Interlocked.CompareExchange(ref _winnerScoreSum, 0, 0);

        Dictionary<string, long> wins;
        lock (_winsLock) { wins = new Dictionary<string, long>(_winsByMutator, StringComparer.Ordinal); }

        var avg = inv == 0 ? 0.0 : sum / inv;
        return new MultiverseTelemetrySnapshot(
            Invocations: inv,
            VariantsGenerated: vg,
            FrontierTotal: fr,
            DroppedDominated: drop,
            AverageWinnerWeightedScore: avg,
            WinsByMutator: wins);
    }

    /// <summary>Test-only — clears the in-process snapshot. Does not touch OTel.</summary>
    public static void ResetForTests()
    {
        Interlocked.Exchange(ref _invocations, 0);
        Interlocked.Exchange(ref _variantsGenerated, 0);
        Interlocked.Exchange(ref _frontierTotal, 0);
        Interlocked.Exchange(ref _droppedDominated, 0);
        Interlocked.Exchange(ref _winnerScoreSum, 0);
        lock (_winsLock) { _winsByMutator.Clear(); }
    }
}

/// <summary>BNOS Post-G5 — point-in-time snapshot of the Pareto loop counters.</summary>
public sealed record MultiverseTelemetrySnapshot(
    long Invocations,
    long VariantsGenerated,
    long FrontierTotal,
    long DroppedDominated,
    double AverageWinnerWeightedScore,
    IReadOnlyDictionary<string, long> WinsByMutator);
