// RQ.7 — OrchestratorService consumer for the render-queue completion bus events.
//
// Closes the render → state-machine loop. CinematicRenderService publishes
// RenderReadyEvent when an entire RenderBatch reaches Done; this handler flips
// every LanguageJob.VideoStatus → Completed for the JobId, then re-projects
// the job-level status via IJobStatusProjector (per docs/PIPELINE_RULES.md §8
// rollup, all-langs-Video-Done → JobStatus.VideoReady / ContentStatus.VideosRendered).
//
// The handler is intentionally idempotent — re-delivering the same RenderReady
// for an already-completed batch is a no-op (status is already Completed; the
// projector is also idempotent on no-op transitions).
//
// Sister handler: RenderBatchFailedEventHandler (failure path).

using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Messaging;

namespace OrchestratorService.MessageHandlers.Render;

public sealed class RenderReadyEventHandler : IMessageHandler<RenderReadyEvent>
{
    public const string Exchange   = "render";
    public const string RoutingKey = "render.batch.ready";

    private readonly PipelineDbContext _db;
    private readonly IJobStatusProjector _projector;
    private readonly IJobOutcomeStore? _outcomes;
    private readonly IJobCognitivePlanStore? _planStore;
    private readonly IRenderOutputCacheStore? _dnaCache;
    private readonly ILogger<RenderReadyEventHandler> _logger;

    public RenderReadyEventHandler(
        PipelineDbContext db,
        IJobStatusProjector projector,
        ILogger<RenderReadyEventHandler> logger,
        IJobOutcomeStore? outcomes = null,
        IJobCognitivePlanStore? planStore = null,
        IRenderOutputCacheStore? dnaCache = null)
    {
        _db = db;
        _projector = projector;
        _outcomes = outcomes;
        _planStore = planStore;
        _dnaCache = dnaCache;
        _logger = logger;
    }

    public async Task HandleAsync(Envelope<RenderReadyEvent> envelope, CancellationToken ct)
    {
        var p = envelope.Payload;
        _logger.LogInformation(
            "RQ.7: RenderReady received. JobId={JobId}, BatchId={BatchId}, Total={Total}, Successful={Successful}, Failed={Failed}",
            p.JobId, p.BatchId, p.TotalJobs, p.SuccessfulJobs, p.FailedJobs);

        // Idempotent: flip every LanguageJob in this batch's parent job to VideoStatus=Completed.
        // Only touches rows that aren't already terminal — never overwrites a Failed row.
        var langs = await _db.LanguageJobs
            .Where(l => l.JobId == p.JobId)
            .ToListAsync(ct);

        if (langs.Count == 0)
        {
            // Tolerate orphans: a render-ready may arrive after job deletion, or
            // for a JobId the orchestrator never knew about (cross-environment leak).
            _logger.LogWarning(
                "RQ.7: RenderReady for unknown JobId={JobId} — no LanguageJobs found (orphaned).",
                p.JobId);
            return;
        }

        var changed = 0;
        foreach (var lang in langs)
        {
            // Never trample a Failed row — that's a hard-fail latch managed elsewhere.
            if (lang.VideoStatus == StageStatus.Failed) continue;
            if (lang.VideoStatus == StageStatus.Completed) continue;

            lang.VideoStatus = StageStatus.Completed;
            lang.UpdatedAt = DateTime.UtcNow;
            changed++;
        }

        if (changed > 0)
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "RQ.7: Flipped {Count}/{Total} LanguageJob.VideoStatus → Completed for JobId={JobId}",
                changed, langs.Count, p.JobId);
        }

        // Re-project job-level status regardless of `changed` — projector is idempotent
        // on no-op transitions and we want a fresh rollup even on duplicate deliveries.
        await _projector.ProjectAsync(p.JobId, ct);

        // Phase H — capture outcome for the cognitive plane's learning loop.
        // Best-effort: failures here MUST NOT break the batch-ready handler
        // (the orchestrator state is already correct).
        //
        // Innovation 4.1 — Replay Vault: when a snapshot exists for this JobId
        // we promote the captured outcome from "skeleton" (Intent placeholder,
        // 0 ETA, empty engines) to RICH (real intent, real ETA, real engines).
        if (_outcomes is not null)
        {
            try
            {
                var job = await _db.Jobs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == p.JobId, ct);

                var createdAtUtc = job?.CreatedAt ?? p.ReadyAtUtc;
                var wallTimeMs   = (long)Math.Max(0, (p.ReadyAtUtc - createdAtUtc).TotalMilliseconds);

                JobCognitivePlanSnapshot? snap = null;
                if (_planStore is not null)
                {
                    try { snap = await _planStore.GetAsync(p.JobId, ct); }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Replay Vault: snapshot lookup failed for JobId={JobId}", p.JobId);
                    }
                }

                var record = new JobOutcomeRecord(
                    JobId:              p.JobId,
                    Intent:             snap?.Intent             ?? UserRenderIntent.Parallax2_5D,
                    FinalStage:         JobLifecycleStage.ExportReady,
                    Succeeded:          p.FailedJobs == 0,
                    PredictedEtaMs:     snap?.PredictedEtaP50Ms   ?? 0,
                    ActualWallTimeMs:   wallTimeMs,
                    TotalSceneCount:    snap?.TotalSceneCount     ?? p.TotalJobs,
                    BlenderSceneCount:  snap?.BlenderSceneCount   ?? 0,
                    FallbackSceneCount: snap?.FallbackSceneCount  ?? 0,
                    ReuseCount:         snap?.ReuseCount          ?? 0,
                    RegenerateCount:    snap?.RegenerateCount     ?? 0,
                    TotalAssetSlots:    snap?.TotalAssetSlots     ?? p.TotalJobs,
                    EnginesUsed:        snap?.EnginesPlanned      ?? Array.Empty<string>(),
                    EnginesFailed:      Array.Empty<string>(),
                    CompletedAtUtc:     new DateTimeOffset(DateTime.SpecifyKind(p.ReadyAtUtc, DateTimeKind.Utc)));

                await _outcomes.AppendAsync(record, ct);

                // Innovation 4.2 — Cinematic DNA Fingerprint cache. ONLY on
                // success, ONLY when the snapshot carries a fingerprint
                // (i.e. plan-time path captured one). Best-effort.
                if (_dnaCache is not null && p.FailedJobs == 0
                    && snap is not null && !string.IsNullOrEmpty(snap.Fingerprint))
                {
                    try
                    {
                        var entry = new RenderOutputCacheEntry(
                            Fingerprint:      snap.Fingerprint,
                            SourceJobId:      p.JobId,
                            ScriptHash:       snap.ScriptHash,
                            Intent:           snap.Intent,
                            DominantMode:     InferDominantMode(snap),
                            TotalSceneCount:  snap.TotalSceneCount,
                            ActualWallTimeMs: wallTimeMs,
                            CompletedAtUtc:   record.CompletedAtUtc);
                        await _dnaCache.SaveAsync(entry, ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "Cinematic DNA: cache upsert failed for JobId={JobId} Fp={Fp}",
                            p.JobId, snap.Fingerprint);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Phase H: outcome capture failed for JobId={JobId}", p.JobId);
            }
        }
    }

    /// <summary>
    /// Best-effort inference of the dominant render mode from the snapshot.
    /// We don't carry DominantMode on the snapshot directly — derive from
    /// scene-count split: BlenderSceneCount &gt; 0 ⇒ Cinematic3D, else Slideshow.
    /// </summary>
    private static SharedLibrary.Enums.RenderMode InferDominantMode(JobCognitivePlanSnapshot snap)
    {
        if (snap.BlenderSceneCount > 0) return SharedLibrary.Enums.RenderMode.BlenderParametric;
        return SharedLibrary.Enums.RenderMode.Slideshow;
    }
}
