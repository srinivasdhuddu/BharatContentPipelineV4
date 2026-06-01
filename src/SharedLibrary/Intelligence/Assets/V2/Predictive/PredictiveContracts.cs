// AL8 — Asset Library v2 · Predictive Pre-Generation contracts.
//
// Pure data + interfaces.  Sealed records, primary-ctor only.  No EF /
// DbContext touch at this phase — production binding goes downstream
// against ai.AssetPredictiveQueue; tests use the in-mem queue from
// AssetLibraryV8PredictiveTests.
//
// Reason-trace namespaces:
//   • asset.predict.scheduler   — PlanDemand outputs
//   • asset.predict.queue       — Enqueue / Dequeue
//   • asset.predict.drainer     — worker drain loop

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Predictive;

/// <summary>
/// One upcoming Cinema-OS job: a (StoryId, Bcp47) pair with the asset
/// kinds the scenegraph will consume.  Nativity is the BCP-47 leaf;
/// the scheduler walks the family tree only when re-searching, never
/// when planning.
/// </summary>
public sealed record PlannedJob(
    string JobId,
    string StoryId,
    string Bcp47,
    System.Collections.Immutable.ImmutableArray<AssetSearchSpec> RequiredAssets);

/// <summary>
/// Sealed 3-verdict union returned by <c>PredictiveScheduler.PlanDemand</c>
/// for a single (job, asset-spec) tuple.
/// </summary>
public abstract record PredictiveDemand(string Reason)
{
    /// <summary>Search hit / degraded-hit on this spec — already covered, no enqueue.</summary>
    public sealed record AlreadyCovered(AssetSearchSpec Spec, string Reason) : PredictiveDemand(Reason);

    /// <summary>Spec hard-blocked by policy — never enqueue (no silent override).</summary>
    public sealed record Blocked(AssetSearchSpec Spec, string Reason) : PredictiveDemand(Reason);

    /// <summary>Spec missing — pre-generate during idle window.</summary>
    public sealed record Enqueue(GenerationSpec Spec, string Reason) : PredictiveDemand(Reason);
}

/// <summary>
/// Append-only queue of pre-generation specs, deduplicated by spec
/// equality.  Production binds an EF repository over
/// <c>ai.AssetPredictiveQueue</c>; tests pass an in-mem queue.  All
/// methods MUST be thread-safe.
/// </summary>
public interface IAssetPredictiveQueue
{
    /// <summary>
    /// Enqueue a spec.  Returns true iff the spec was new (deduped on
    /// value-equality of the GenerationSpec).  Re-enqueue is a no-op.
    /// </summary>
    bool Enqueue(GenerationSpec spec);

    /// <summary>
    /// Drain up to <paramref name="max"/> oldest pending specs.  Each
    /// returned spec MUST be removed from the queue atomically; a worker
    /// that crashes after Dequeue but before Register will lose the spec
    /// (acceptable — predictive is best-effort).
    /// </summary>
    IReadOnlyList<GenerationSpec> Dequeue(int max);

    /// <summary>Snapshot of currently-pending specs in append order.</summary>
    IReadOnlyList<GenerationSpec> Pending();

    /// <summary>Pending count (cheap; for diagnostics + drain budgeting).</summary>
    int Count { get; }
}
