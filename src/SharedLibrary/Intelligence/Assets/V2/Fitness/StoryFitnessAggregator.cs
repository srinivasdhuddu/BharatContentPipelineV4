// AL7 — Asset Library v2 · Story-Fitness writer + aggregator.
//
// Pure-static.  Writer = thin wrapper that validates an event before
// appending.  Aggregator = deterministic EWMA fold over the event log,
// keyed by (AssetId, StoryId, Nativity, Mood).
//
// EWMA recurrence (charter rule #4 — determinism):
//     f_0   = x_0
//     f_n   = α · x_n + (1 - α) · f_{n-1}
// Default α = 0.2 (10-event half-life ≈ 3.1 events).  Same event
// stream → same snapshot, byte-for-byte.  No clock, no PRNG.
//
// Reason-trace asset.fitness.event / asset.fitness.agg.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Fitness;

public static class StoryFitnessWriter
{
    public const string Ns = "asset.fitness.event";

    /// <summary>Validate + append.  Throws on null log or invalid quality.</summary>
    public static void Record(IAssetUsageEventLog log, AssetUsageEvent ev)
    {
        if (log is null) throw new ArgumentNullException(nameof(log));
        if (ev is null) throw new ArgumentNullException(nameof(ev));
        if (string.IsNullOrWhiteSpace(ev.StoryId))
            throw new ArgumentException($"{Ns}: StoryId is empty.", nameof(ev));
        if (string.IsNullOrWhiteSpace(ev.Nativity))
            throw new ArgumentException($"{Ns}: Nativity is empty.", nameof(ev));
        if (string.IsNullOrWhiteSpace(ev.Mood))
            throw new ArgumentException($"{Ns}: Mood is empty.", nameof(ev));
        if (double.IsNaN(ev.ObservedQuality) || ev.ObservedQuality < 0.0 || ev.ObservedQuality > 1.0)
            throw new ArgumentException(
                $"{Ns}: ObservedQuality must be in [0,1] (got {ev.ObservedQuality}).", nameof(ev));

        log.Write(ev);
    }
}

public static class StoryFitnessAggregator
{
    public const string Ns = "asset.fitness.agg";

    /// <summary>Default smoothing factor.  10-sample window ≈ half-life 3.1.</summary>
    public const double DefaultAlpha = 0.2;

    /// <summary>
    /// Fold the entire event log into a deterministic <see cref="FitnessSnapshot"/>.
    /// Order of <see cref="IAssetUsageEventLog.All"/> is the canonical
    /// stream — callers must keep events in append order for replayable fitness.
    /// </summary>
    public static FitnessSnapshot Fold(IAssetUsageEventLog log, double alpha = DefaultAlpha)
    {
        if (log is null) throw new ArgumentNullException(nameof(log));
        if (double.IsNaN(alpha) || alpha <= 0.0 || alpha > 1.0)
            throw new ArgumentException($"{Ns}: alpha must be in (0,1] (got {alpha}).", nameof(alpha));

        var events = log.All();
        var running = new Dictionary<FitnessKey, (double F, int N)>(capacity: 64);

        foreach (var ev in events)
        {
            var key = new FitnessKey(ev.AssetId, ev.StoryId, ev.Nativity, ev.Mood);
            if (!running.TryGetValue(key, out var prior))
            {
                running[key] = (ev.ObservedQuality, 1);
            }
            else
            {
                var f = alpha * ev.ObservedQuality + (1.0 - alpha) * prior.F;
                running[key] = (f, prior.N + 1);
            }
        }

        var b = ImmutableDictionary.CreateBuilder<FitnessKey, FitnessEntry>();
        foreach (var (k, v) in running)
            b[k] = new FitnessEntry(v.F, v.N);

        return new FitnessSnapshot(
            Entries: b.ToImmutable(),
            Alpha: alpha,
            TotalEvents: events.Count,
            Reason: $"{Ns}: folded {events.Count} events → {running.Count} keys (α={alpha:0.###})");
    }
}
