// VL.0 — Video Lab IR segmentation + cache + snapshot contracts (V1).
// Closes COS-critique Gap #2: Video Lab needs an edit-friendly intermediate representation
// of rendered output so "trim scene 4" doesn't re-render scenes 1–3.
//
// Design: rather than mutate the existing RenderIR (consumed by TimelineService + the
// CL.7 DefaultRenderIRCompiler), we add a *segmentation layer on top* that operates
// against any RenderIR. Each segment carries a content hash; an edit produces a new
// IrSegmentSet, and IIncrementalRenderer diffs old-vs-new and emits an
// IncrementalRenderPlan describing which segments need re-render and which can be
// pulled from the segment cache (copy-mux) or concatenated as-is.
using System;
using System.Collections.Generic;

namespace SharedLibrary.Contracts.VideoLab.V1;

/// <summary>
/// One per-scene slice of a RenderIR. The ContentHash is SHA-256 over the
/// canonicalised subset of inputs+layers+filters that contribute to this slice's
/// time window. If two segments share a hash, their rendered MP4 is bit-identical
/// and one can substitute for the other (drives the segment cache + copy-mux fast path).
/// </summary>
public sealed record IrSegment(
    int SceneNumber,
    int InTimeMs,
    int OutTimeMs,
    /// <summary>SHA-256 hex (64 chars) of the canonical bytes; uniquely identifies this segment's render output.</summary>
    string ContentHash,
    IReadOnlyList<string> InputIds,
    IReadOnlyList<int> LayerOrders,
    IReadOnlyList<string> FilterNames)
{
    public int DurationMs => OutTimeMs - InTimeMs;
}

/// <summary>The full segmentation of one RenderIR — ordered by SceneNumber asc.</summary>
public sealed record IrSegmentSet(
    Guid JobId,
    Guid SnapshotId,
    string IrVersion,
    int TotalDurationMs,
    IReadOnlyList<IrSegment> Segments,
    DateTime SegmentedAtUtc);

/// <summary>One row in the segment cache. Keyed on ContentHash; cleanup is LRU+age-based.</summary>
public sealed record SegmentCacheEntry(
    string ContentHash,
    string CachedMp4Path,
    int DurationMs,
    long FileSizeBytes,
    DateTime CreatedAtUtc,
    DateTime LastUsedAtUtc,
    int HitCount);

/// <summary>An immutable point-in-time view of a job's timeline. Branchable — every Save
/// creates a new snapshot with a parent pointer, so users can compare/revert. Snapshot N+1
/// referencing snapshot N enables N-level undo for free.</summary>
public sealed record TimelineSnapshot(
    Guid SnapshotId,
    Guid JobId,
    Guid? ParentSnapshotId,
    string AuthorPrincipal,
    /// <summary>Reason captured for audit (e.g. "trim scene 4 by 400ms", "swap-voice scene 2").</summary>
    string EditDescription,
    /// <summary>Full RenderIR JSON — fat snapshots are intentional; storage is cheap, branching is the value.</summary>
    string RenderIrJson,
    DateTime CreatedAtUtc);

/// <summary>A user-recorded or uploaded audio clip injected into the timeline (mic intro, replacement TTS).</summary>
public sealed record UserVoiceClip(
    Guid ClipId,
    Guid JobId,
    string OriginalFileName,
    string StoredPath,
    int DurationMs,
    int SampleRateHz,
    int Channels,
    /// <summary>The IR input id this clip is bound to once placed onto the Voice lane.</summary>
    string? PlacedAsInputId,
    /// <summary>Scene number this clip replaced (null = inserted as a new segment).</summary>
    int? ReplacesSceneNumber,
    DateTime UploadedAtUtc);

/// <summary>
/// Plan output by IIncrementalRenderer.DiffAsync(oldSet, newSet).
/// Operators see both numbers in the UI: "Re-rendering 1 of 5 scenes (~5s)".
/// </summary>
public sealed record IncrementalRenderPlan(
    Guid JobId,
    Guid OldSnapshotId,
    Guid NewSnapshotId,
    /// <summary>Segments whose hash changed — must be re-rendered.</summary>
    IReadOnlyList<IrSegment> DirtySegments,
    /// <summary>Segments whose hash matched a cache entry — copy-mux from cached MP4.</summary>
    IReadOnlyList<IrSegment> CachedSegments,
    /// <summary>Segments whose hash was unchanged from the previous snapshot — concat as-is.</summary>
    IReadOnlyList<IrSegment> UnchangedSegments,
    /// <summary>Final concat order (by SceneNumber). The renderer walks this to assemble the MP4.</summary>
    IReadOnlyList<int> SceneConcatOrder,
    /// <summary>Estimated wall time in ms based on dirty-segment count × per-segment cost.</summary>
    int EstimatedWallTimeMs,
    DateTime PlannedAtUtc);

// ---- Bus events (MessageCatalog reservation: videolab.* exchange) ----

/// <summary>Emitted when a new TimelineSnapshot is persisted. Producer: VideoLabService.</summary>
public sealed record TimelineSnapshotCreatedEvent(
    Guid JobId,
    Guid SnapshotId,
    Guid? ParentSnapshotId,
    string AuthorPrincipal,
    string EditDescription,
    DateTime CreatedAtUtc);

/// <summary>Emitted when the operator hits "Publish" — locks the snapshot + hands off to M6 Audit.
/// Producer: VideoLabService → Orchestrator + YouTubeService.</summary>
public sealed record VideoLabFinalizedEvent(
    Guid JobId,
    Guid SnapshotId,
    string FinalMp4Path,
    int FinalDurationMs,
    int TotalSegmentsRendered,
    int CachedSegmentsReused,
    DateTime FinalizedAtUtc);
