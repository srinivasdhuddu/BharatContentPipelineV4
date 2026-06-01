// RQ.0 — Render Queue contracts (V1).
// Sister of AssetIntelligenceContracts (AI.1). Closes COS-critique Gap #1: render is no
// longer inline-coupled to the orchestrator request thread. Per-scene jobs flow through a
// bounded queue (cold-start: in-process Channel; production: Hangfire `render` queue).
//
// Lifecycle (per video render request):
//   ScriptLocked + AssetReady
//     → RenderJobBatch enqueued (one RenderJob per (scene, language) pair)
//     → IRenderJobDispatcher routes each job to the correct IRenderEngine based on Mode
//     → RenderJobProgressEvent emitted on each scene completion
//     → IRenderReadinessGate aggregates; when batch is 100% Done → RenderReadyEvent
//     → OrchestratorService transitions Rendering → ReadyForCompose (FFmpeg final)
//
// All records are immutable + JSON-friendly (positional records, no DateTime defaults).
using System;
using System.Collections.Generic;

namespace SharedLibrary.Contracts.Render.V1;

/// <summary>The render strategy chosen by RenderModePlanner (RM.5) for a given scene.</summary>
public enum RenderMode
{
    /// <summary>Default — 2.5D cinematic engine using keyframe acting (RM.4 HeuristicRenderDirector).</summary>
    Cinematic2D = 0,
    /// <summary>Cheapest fallback — image + Ken Burns + TTS only.</summary>
    Slideshow = 1,
    /// <summary>Predefined Blender rigs, parametric input (BL milestone).</summary>
    BlenderParametric = 2,
    /// <summary>ML.NET-directed Blender (camera/character/env decided by INTEL heads).</summary>
    BlenderAutoDirected = 3
}

/// <summary>Per-scene-per-language render job state.</summary>
public enum RenderJobStatus
{
    Queued = 0,
    Dispatched = 1,
    Running = 2,
    Done = 3,
    Failed = 4,
    DeadLettered = 5
}

/// <summary>
/// One unit of render work. Always scoped to (jobId, language, sceneNumber, mode).
/// Idempotency key = `Key`; duplicate enqueues with the same Key are ignored by the store.
/// </summary>
public sealed record RenderJob(
    Guid RenderJobId,
    Guid JobId,
    Guid BatchId,
    string Language,
    int SceneNumber,
    RenderMode Mode,
    /// <summary>Path under bharat_media/jobs/{jobId}/ for this scene's resolved assets (per AI.9 symlink view).</summary>
    string SceneWorkspacePath,
    /// <summary>Where the engine will write its output (per-scene .mp4 + manifest).</summary>
    string OutputDirectory,
    int AttemptNumber,
    DateTime EnqueuedAtUtc)
{
    public string Key => $"{JobId}:{Language}:{SceneNumber:000}";
}

/// <summary>Aggregated state of one render batch (all scenes for a single job + language set).</summary>
public sealed record RenderBatch(
    Guid BatchId,
    Guid JobId,
    IReadOnlyList<string> Languages,
    int TotalScenes,
    int TotalJobs,
    DateTime StartedAtUtc);

/// <summary>Outcome of a single render attempt — written by the engine, read by the readiness gate.</summary>
public sealed record RenderJobOutcome(
    Guid RenderJobId,
    Guid JobId,
    Guid BatchId,
    string Key,
    RenderJobStatus Status,
    string? OutputPath,
    string? ErrorReason,
    int AttemptNumber,
    int DurationMs,
    DateTime ResolvedAtUtc);

// ---- Bus events (MessageCatalog reservation: render.* exchange) ----

/// <summary>Emitted on every scene completion (success or failure). Producer: CinematicRenderService.</summary>
public sealed record RenderJobProgressEvent(
    Guid JobId,
    Guid BatchId,
    Guid RenderJobId,
    string Key,
    RenderJobStatus Status,
    int CompletedJobs,
    int TotalJobs,
    DateTime UpdatedAtUtc);

/// <summary>Emitted exactly once per batch when all jobs reach Done. Producer: CinematicRenderService.</summary>
public sealed record RenderReadyEvent(
    Guid JobId,
    Guid BatchId,
    int TotalJobs,
    int SuccessfulJobs,
    int FailedJobs,
    DateTime ReadyAtUtc);

/// <summary>Emitted when a batch is abandoned (any job dead-lettered after retries). Producer: CinematicRenderService.</summary>
public sealed record RenderBatchFailedEvent(
    Guid JobId,
    Guid BatchId,
    int CompletedJobs,
    int TotalJobs,
    string DeadLetteredKey,
    string Reason,
    DateTime FailedAtUtc);
