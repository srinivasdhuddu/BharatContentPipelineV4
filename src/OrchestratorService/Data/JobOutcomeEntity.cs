// VL.cog.feedback — Phase H: EF row for IJobOutcomeStore persistence.
//
// One-to-one shadow of SharedLibrary.Intelligence.VideoLab.JobOutcomeRecord.
// Lists are stored as JSON via PipelineDbContext value-converters (matches
// the existing pattern for PipelineJob.SceneImagesByVariant et al).
//
// Why a separate entity (vs persisting the record directly):
//   • Records can't be EF-tracked safely (init-only props + value equality
//     trip change tracking).
//   • Keeping the SharedLibrary record persistence-agnostic preserves the
//     "pure projection" stance of RenderOutcomeJournal.
//   • The EF row owns indexes (CompletedAtUtc DESC, Intent) that the
//     refresher hits on every projection.
//
// Locked properties:
//   • PRIMARY KEY = JobId. Re-deliveries with the same JobId UPDATE in
//     place (see EfJobOutcomeStore.AppendAsync), matching the in-memory
//     store's idempotency contract.

using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Data;

/// <summary>
/// EF row backing <see cref="IJobOutcomeStore"/>. One per terminal job.
/// </summary>
public sealed class JobOutcomeEntity
{
    /// <summary>Primary key — the orchestrator's JobId.</summary>
    public Guid JobId { get; set; }

    /// <summary>User-selected render intent at job creation.</summary>
    public UserRenderIntent Intent { get; set; }

    /// <summary>Stage the job rested at (typically ExportReady or a failure stage).</summary>
    public JobLifecycleStage FinalStage { get; set; }

    /// <summary>True iff the job reached ExportReady AND no engine reported failure.</summary>
    public bool Succeeded { get; set; }

    /// <summary>ETA's P50 prediction at submit time (ms).</summary>
    public long PredictedEtaMs { get; set; }

    /// <summary>Wall-clock ms from submit to terminal stage.</summary>
    public long ActualWallTimeMs { get; set; }

    public int TotalSceneCount { get; set; }
    public int BlenderSceneCount { get; set; }
    public int FallbackSceneCount { get; set; }
    public int ReuseCount { get; set; }
    public int RegenerateCount { get; set; }
    public int TotalAssetSlots { get; set; }

    /// <summary>JSON-serialised list (PipelineDbContext converter).</summary>
    public List<string> EnginesUsed { get; set; } = new();

    /// <summary>JSON-serialised list (PipelineDbContext converter).</summary>
    public List<string> EnginesFailed { get; set; } = new();

    public DateTimeOffset CompletedAtUtc { get; set; }

    /// <summary>Innovation 4.4 — typed failure reason. Defaults to Unknown for legacy / success rows.</summary>
    public RenderFailureReason FailureReason { get; set; } = RenderFailureReason.Unknown;

    /// <summary>Project to the SharedLibrary record (used for cache rebuild).</summary>
    public JobOutcomeRecord ToRecord() =>
        new(
            JobId:              JobId,
            Intent:             Intent,
            FinalStage:         FinalStage,
            Succeeded:          Succeeded,
            PredictedEtaMs:     PredictedEtaMs,
            ActualWallTimeMs:   ActualWallTimeMs,
            TotalSceneCount:    TotalSceneCount,
            BlenderSceneCount:  BlenderSceneCount,
            FallbackSceneCount: FallbackSceneCount,
            ReuseCount:         ReuseCount,
            RegenerateCount:    RegenerateCount,
            TotalAssetSlots:    TotalAssetSlots,
            EnginesUsed:        EnginesUsed.ToArray(),
            EnginesFailed:      EnginesFailed.ToArray(),
            CompletedAtUtc:     CompletedAtUtc,
            FailureReason:      FailureReason);

    /// <summary>Hydrate from the SharedLibrary record (used on AppendAsync).</summary>
    public static JobOutcomeEntity FromRecord(JobOutcomeRecord r) =>
        new()
        {
            JobId              = r.JobId,
            Intent             = r.Intent,
            FinalStage         = r.FinalStage,
            Succeeded          = r.Succeeded,
            PredictedEtaMs     = r.PredictedEtaMs,
            ActualWallTimeMs   = r.ActualWallTimeMs,
            TotalSceneCount    = r.TotalSceneCount,
            BlenderSceneCount  = r.BlenderSceneCount,
            FallbackSceneCount = r.FallbackSceneCount,
            ReuseCount         = r.ReuseCount,
            RegenerateCount    = r.RegenerateCount,
            TotalAssetSlots    = r.TotalAssetSlots,
            EnginesUsed        = new List<string>(r.EnginesUsed ?? Array.Empty<string>()),
            EnginesFailed      = new List<string>(r.EnginesFailed ?? Array.Empty<string>()),
            CompletedAtUtc     = r.CompletedAtUtc,
            FailureReason      = r.FailureReason,
        };
}
