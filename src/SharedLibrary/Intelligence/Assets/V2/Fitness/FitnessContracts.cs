// AL7 — Asset Library v2 · Story-Fitness Learning contracts.
//
// Pure data + interfaces.  Sealed records, primary-ctor only.  No
// EF / DbContext touch at this phase — production binding goes
// downstream against ai.AssetUsageEvents; tests use the in-mem log
// from StoryFitnessTests.
//
// Reason-trace namespaces:
//   • asset.fitness.event   — events written by StoryFitnessWriter
//   • asset.fitness.agg     — fold output from StoryFitnessAggregator
//   • asset.fitness.boost   — score promotion in StoryFitnessBoost

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Fitness;

/// <summary>
/// One observation: a renderer used <see cref="AssetId"/> in the
/// (<see cref="StoryId"/>, <see cref="Nativity"/>, <see cref="Mood"/>)
/// combination, and the post-render quality came back as
/// <see cref="ObservedQuality"/> ∈ [0, 1] (0 = scrapped, 1 = hero).
/// </summary>
/// <remarks>
/// The triple (StoryId, Nativity, Mood) is the boost key.  Different
/// stories must NOT pollute each other's fitness.  Mood is a free-form
/// lowercase-snake string ("warrior", "tender", "comedic", …) — the
/// caller decides taxonomy; the aggregator only needs equality.
/// </remarks>
public sealed record AssetUsageEvent(
    Guid AssetId,
    string StoryId,
    string Nativity,
    string Mood,
    double ObservedQuality,
    DateTime OccurredAtUtc);

/// <summary>
/// Append-only log of usage events.  Production binds an EF repository
/// over <c>ai.AssetUsageEvents</c>; tests pass an in-mem list.  All
/// methods MUST be thread-safe.
/// </summary>
public interface IAssetUsageEventLog
{
    /// <summary>Append a single event.  Never mutates existing rows.</summary>
    void Write(AssetUsageEvent ev);

    /// <summary>Snapshot of every recorded event in append order.</summary>
    IReadOnlyList<AssetUsageEvent> All();
}

/// <summary>
/// Composite key under which fitness is aggregated.  Hashed by value
/// equality; the aggregator's dictionary keys MUST match exactly to
/// guarantee deterministic boost.
/// </summary>
public sealed record FitnessKey(
    Guid AssetId,
    string StoryId,
    string Nativity,
    string Mood);

/// <summary>
/// Frozen output of <see cref="StoryFitnessAggregator.Fold"/> — an
/// immutable EWMA snapshot the searcher consumes.  Per-key field:
/// <see cref="Fitness"/> ∈ [0, 1] AND <see cref="SampleCount"/> ≥ 1.
/// </summary>
public sealed record FitnessSnapshot(
    ImmutableDictionary<FitnessKey, FitnessEntry> Entries,
    double Alpha,
    int TotalEvents,
    string Reason);

/// <summary>One row in a <see cref="FitnessSnapshot"/>.</summary>
public sealed record FitnessEntry(
    double Fitness,
    int SampleCount);
