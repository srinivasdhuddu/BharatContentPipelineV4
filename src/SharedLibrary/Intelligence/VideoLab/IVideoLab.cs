// VL.0 — Video Lab seam interfaces (cold-start).
// Mirrors AI / RQ pattern. Cold-start impls in this folder; production swaps (EF + FFmpeg)
// land at VL.x microservice-shell batch behind these unchanged interfaces.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;
using RenderIRDoc = SharedLibrary.Models.World.RenderIR;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Pure deterministic transform: RenderIR + scene boundaries → IrSegmentSet with content hashes.</summary>
public interface IIrSegmenter
{
    IrSegmentSet Segment(Guid jobId, Guid snapshotId, RenderIRDoc ir, IReadOnlyList<SceneBoundary> sceneBoundaries);
}

/// <summary>Two-tuple identifying a scene's [in, out) window in the IR's master timeline.</summary>
public sealed record SceneBoundary(int SceneNumber, int InTimeMs, int OutTimeMs);

/// <summary>SHA-256 over canonical bytes of (subset-of-inputs ⊕ subset-of-layers ⊕ subset-of-filters).</summary>
public interface ISegmentHasher
{
    string Hash(RenderIRDoc ir, IReadOnlyList<string> inputIds, IReadOnlyList<int> layerOrders, IReadOnlyList<string> filterNames);
}

/// <summary>
/// Diffs an old IrSegmentSet against a new one and emits an IncrementalRenderPlan.
/// Cold-start = pure plan calculation (no FFmpeg). Real FFmpeg execution lands at VL.x
/// inside VideoLabService behind the same interface.
/// </summary>
public interface IIncrementalRenderer
{
    Task<IncrementalRenderPlan> PlanAsync(IrSegmentSet? oldSet, IrSegmentSet newSet, CancellationToken ct = default);
}

/// <summary>Content-hash-keyed cache of rendered MP4 segments. LRU eviction policy lives in the impl.</summary>
public interface ISegmentCacheStore
{
    Task<SegmentCacheEntry?> FindByHashAsync(string contentHash, CancellationToken ct = default);
    Task UpsertAsync(SegmentCacheEntry entry, CancellationToken ct = default);
    Task<int> EvictOlderThanAsync(DateTime threshold, CancellationToken ct = default);
}

/// <summary>Append-only timeline snapshot store. Snapshots form a parent-pointer DAG (branching is allowed).</summary>
public interface ITimelineSnapshotStore
{
    Task InsertAsync(TimelineSnapshot snapshot, CancellationToken ct = default);
    Task<TimelineSnapshot?> FindAsync(Guid snapshotId, CancellationToken ct = default);
    Task<IReadOnlyList<TimelineSnapshot>> ListByJobAsync(Guid jobId, CancellationToken ct = default);
}
