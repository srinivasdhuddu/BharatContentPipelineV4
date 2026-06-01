// RQ.7 — OrchestratorService consumer for render-batch failure events.
//
// CinematicRenderService publishes RenderBatchFailedEvent when a job in the batch
// is dead-lettered after retries (RQ.4 InProcessRenderReadinessGate suppresses
// RenderReady when DeadLettered status is set; the dispatcher publishes this
// event instead). This handler flips the affected LanguageJob.VideoStatus →
// Failed, which the JobStatusProjector hard-fail rule rolls up to
// JobStatus.Failed / ContentStatus.Failed.
//
// Language resolution: the DeadLetteredKey carries the canonical
// "{JobId}:{Language}:{Scene:000}" RenderJob.Key (RQ.0). We parse Language out
// of position [1]. If the parse fails (malformed key), we fail-all-languages
// since the batch as a whole is abandoned.

using Microsoft.EntityFrameworkCore;
using OrchestratorService.Data;
using OrchestratorService.Services;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Messaging;

namespace OrchestratorService.MessageHandlers.Render;

public sealed class RenderBatchFailedEventHandler : IMessageHandler<RenderBatchFailedEvent>
{
    public const string Exchange   = "render";
    public const string RoutingKey = "render.batch.failed";

    private readonly PipelineDbContext _db;
    private readonly IJobStatusProjector _projector;
    private readonly IJobOutcomeStore? _outcomes;
    private readonly IJobCognitivePlanStore? _planStore;
    private readonly ILogger<RenderBatchFailedEventHandler> _logger;

    public RenderBatchFailedEventHandler(
        PipelineDbContext db,
        IJobStatusProjector projector,
        ILogger<RenderBatchFailedEventHandler> logger,
        IJobOutcomeStore? outcomes = null,
        IJobCognitivePlanStore? planStore = null)
    {
        _db = db;
        _projector = projector;
        _outcomes = outcomes;
        _planStore = planStore;
        _logger = logger;
    }

    public async Task HandleAsync(Envelope<RenderBatchFailedEvent> envelope, CancellationToken ct)
    {
        var p = envelope.Payload;
        _logger.LogError(
            "RQ.7: RenderBatchFailed. JobId={JobId}, BatchId={BatchId}, Completed={Completed}/{Total}, DeadLetteredKey={Key}, Reason={Reason}",
            p.JobId, p.BatchId, p.CompletedJobs, p.TotalJobs, p.DeadLetteredKey, p.Reason);

        var langs = await _db.LanguageJobs
            .Where(l => l.JobId == p.JobId)
            .ToListAsync(ct);

        if (langs.Count == 0)
        {
            _logger.LogWarning(
                "RQ.7: RenderBatchFailed for unknown JobId={JobId} — no LanguageJobs found (orphaned).",
                p.JobId);
            return;
        }

        // Try to identify the offending language from the DeadLetteredKey ("{JobId}:{Language}:{Scene}").
        // On parse failure or no-match, fail every language since the whole batch is abandoned.
        var failedLanguage = TryParseLanguage(p.DeadLetteredKey);
        var changed = 0;
        foreach (var lang in langs)
        {
            if (lang.VideoStatus == StageStatus.Failed) continue;

            var shouldFail = failedLanguage is null || lang.Language == failedLanguage.Value;
            if (!shouldFail) continue;

            lang.VideoStatus = StageStatus.Failed;
            lang.UpdatedAt = DateTime.UtcNow;
            changed++;
        }

        if (changed > 0)
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogWarning(
                "RQ.7: Flipped {Count}/{Total} LanguageJob.VideoStatus → Failed for JobId={JobId} (parsedLanguage={Lang})",
                changed, langs.Count, p.JobId, failedLanguage?.ToString() ?? "(all)");
        }

        await _projector.ProjectAsync(p.JobId, ct);

        // Phase H — capture failure outcome for the cognitive plane.
        // Innovation 4.1: enrich with plan snapshot when present. The
        // dead-lettered key tells us which engine failed; we mark it in
        // EnginesFailed so the journal's per-engine health rule can demote it.
        if (_outcomes is not null)
        {
            try
            {
                var job = await _db.Jobs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(j => j.Id == p.JobId, ct);

                var createdAtUtc = job?.CreatedAt ?? p.FailedAtUtc;
                var wallTimeMs   = (long)Math.Max(0, (p.FailedAtUtc - createdAtUtc).TotalMilliseconds);

                JobCognitivePlanSnapshot? snap = null;
                if (_planStore is not null)
                {
                    try { snap = await _planStore.GetAsync(p.JobId, ct); }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Replay Vault: snapshot lookup failed for JobId={JobId}", p.JobId);
                    }
                }

                // Best-effort engine attribution: assume the snapshot's planned engines
                // are "in use" and treat them all as failed when we can't pinpoint one.
                // The journal's health rule (FailureRate ≥ 0.20 AND RunCount ≥ 5) will
                // smooth this out across the sample window.
                var enginesUsed   = snap?.EnginesPlanned ?? Array.Empty<string>();
                var enginesFailed = enginesUsed; // batch died → every planned engine carries the blame

                // Innovation 4.4 — Failure Memory: classify the reason once,
                // store it on the outcome. Journal projection turns this into
                // a per-engine failure pattern the router can route around.
                var classifiedReason = RenderFailureClassifier.Classify(p.Reason);

                var record = new JobOutcomeRecord(
                    JobId:              p.JobId,
                    Intent:             snap?.Intent             ?? UserRenderIntent.Parallax2_5D,
                    FinalStage:         JobLifecycleStage.AssetsInFlight, // batch died before export
                    Succeeded:          false,
                    PredictedEtaMs:     snap?.PredictedEtaP50Ms   ?? 0,
                    ActualWallTimeMs:   wallTimeMs,
                    TotalSceneCount:    snap?.TotalSceneCount     ?? p.TotalJobs,
                    BlenderSceneCount:  snap?.BlenderSceneCount   ?? 0,
                    FallbackSceneCount: snap?.FallbackSceneCount  ?? 0,
                    ReuseCount:         snap?.ReuseCount          ?? 0,
                    RegenerateCount:    snap?.RegenerateCount     ?? 0,
                    TotalAssetSlots:    snap?.TotalAssetSlots     ?? p.TotalJobs,
                    EnginesUsed:        enginesUsed,
                    EnginesFailed:      enginesFailed,
                    CompletedAtUtc:     new DateTimeOffset(DateTime.SpecifyKind(p.FailedAtUtc, DateTimeKind.Utc)),
                    FailureReason:      classifiedReason);

                await _outcomes.AppendAsync(record, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Phase H: outcome capture failed for JobId={JobId}", p.JobId);
            }
        }
    }

    /// <summary>
    /// Parse Language from RenderJob.Key format "{JobId}:{Language}:{Scene:000}" (RQ.0).
    /// Returns null if the key is malformed or the language token doesn't map to the enum.
    /// </summary>
    internal static Language? TryParseLanguage(string deadLetteredKey)
    {
        if (string.IsNullOrWhiteSpace(deadLetteredKey)) return null;
        var parts = deadLetteredKey.Split(':');
        if (parts.Length < 3) return null;
        return Enum.TryParse<Language>(parts[1], ignoreCase: true, out var lang) ? lang : null;
    }
}
