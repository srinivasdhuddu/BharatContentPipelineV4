// VL.cog.shortcircuit.exec — Innovation 4.5b: Lifecycle-Gate Skip executor.
//
// The pure planner (RenderShortCircuitPlanner) decides whether a job can
// reuse a cached MP4. This executor is the SIDE-EFFECTING half:
//
//   1. Verifies the planner's verdict is Approved (defence-in-depth).
//   2. Atomically increments the cache hit counter
//      (IRenderOutputCacheStore.IncrementHitAsync).
//   3. Publishes a synthetic RenderReadyEvent on the canonical render
//      exchange so the existing RenderReadyEventHandler can flip the
//      LanguageJob rows + run JobStatusProjector — i.e. the rest of the
//      orchestrator state machine sees a NORMAL render-completion event.
//   4. Returns a structured outcome the caller can log / surface to the
//      UI (Executed vs SkippedNotApproved + estimated savings + the
//      synthetic batch id).
//
// What this DOES NOT do (intentionally — out of session scope):
//   • Copy the MP4 bytes from the source job's storage key to the new
//     job's storage key. The blob layer is the natural next patch.
//   • Update LanguageJob.VideoUrl directly. The RenderReadyEventHandler
//     flips status only — the URL update is part of the same future
//     blob-copy patch.
//
// The executor is unit-testable: it depends only on IRenderOutputCacheStore,
// IMessageBus, and ILogger. Everything else is data-in / data-out.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OrchestratorService.MessageHandlers.Render;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Messaging;

namespace OrchestratorService.Services;

/// <summary>
/// Stable outcome ordinals — never reorder.
/// </summary>
public enum RenderShortCircuitExecutionStatus
{
    SkippedNotApproved = 0,
    Executed           = 1,
    CopyFailed         = 2,
}

/// <summary>
/// Side-effect-bearing result of one short-circuit attempt.
/// </summary>
public sealed record RenderShortCircuitOutcome(
    RenderShortCircuitExecutionStatus Status,
    Guid JobId,
    Guid? SyntheticBatchId,
    Guid? SourceJobId,
    string Fingerprint,
    long EstimatedSavingsMs,
    int ArtifactsCopied,
    long ArtifactBytesCopied,
    string Reason);

/// <summary>
/// Side-effecting partner of <see cref="RenderShortCircuitPlanner"/>.
/// </summary>
public interface IRenderShortCircuitExecutor
{
    Task<RenderShortCircuitOutcome> ExecuteAsync(
        Guid jobId,
        RenderShortCircuitDecision decision,
        int totalScenes,
        CancellationToken ct = default);
}

/// <summary>
/// Production executor: increments the cache-hit counter and publishes a
/// synthetic RenderReadyEvent on the canonical render exchange.
/// </summary>
public sealed class RenderShortCircuitExecutor : IRenderShortCircuitExecutor
{
    private readonly IRenderOutputCacheStore _cache;
    private readonly IMessageBus _bus;
    private readonly IRenderArtifactCopier? _copier;
    private readonly ILogger<RenderShortCircuitExecutor> _logger;

    public RenderShortCircuitExecutor(
        IRenderOutputCacheStore cache,
        IMessageBus bus,
        ILogger<RenderShortCircuitExecutor> logger,
        IRenderArtifactCopier? copier = null)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _bus   = bus   ?? throw new ArgumentNullException(nameof(bus));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _copier = copier;
    }

    public async Task<RenderShortCircuitOutcome> ExecuteAsync(
        Guid jobId,
        RenderShortCircuitDecision decision,
        int totalScenes,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (jobId == Guid.Empty)
            throw new ArgumentException("jobId required.", nameof(jobId));
        if (totalScenes < 0)
            throw new ArgumentOutOfRangeException(nameof(totalScenes), "totalScenes must be ≥ 0.");

        // Defence-in-depth: never short-circuit on a non-Approved verdict.
        if (!decision.ShouldShortCircuit)
        {
            _logger.LogInformation(
                "Short-circuit SKIPPED for JobId={JobId}: verdict={Verdict}, reason={Reason}",
                jobId, decision.Verdict, decision.Reason);
            return new RenderShortCircuitOutcome(
                Status:               RenderShortCircuitExecutionStatus.SkippedNotApproved,
                JobId:                jobId,
                SyntheticBatchId:     null,
                SourceJobId:          decision.SourceJobId,
                Fingerprint:          decision.Fingerprint,
                EstimatedSavingsMs:   0,
                ArtifactsCopied:      0,
                ArtifactBytesCopied:  0,
                Reason:               $"Not executed: {decision.Verdict}.");
        }

        // Step 1 — copy the source job's rendered MP4(s) into the target
        // job's storage location BEFORE we publish the synthetic
        // RenderReadyEvent. If the copy returns AnyArtifactsCopied=false
        // (or throws), we ABORT — we will not publish a "ready" event
        // for a job whose video file does not exist on disk. The
        // optional _copier dep means tests / offline scenarios can still
        // run the publish-only path by leaving the copier null.
        var copyResult = RenderArtifactCopyResult.Empty;
        if (_copier is not null && decision.SourceJobId is { } sourceJobId)
        {
            try
            {
                copyResult = await _copier.CopyAsync(sourceJobId, jobId, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Short-circuit ABORTED for JobId={JobId}: artifact copy threw.",
                    jobId);
                return new RenderShortCircuitOutcome(
                    Status:               RenderShortCircuitExecutionStatus.CopyFailed,
                    JobId:                jobId,
                    SyntheticBatchId:     null,
                    SourceJobId:          decision.SourceJobId,
                    Fingerprint:          decision.Fingerprint,
                    EstimatedSavingsMs:   0,
                    ArtifactsCopied:      0,
                    ArtifactBytesCopied:  0,
                    Reason:               $"Artifact copy failed: {ex.GetType().Name}: {ex.Message}");
            }

            if (!copyResult.IsCompleteCoverage)
            {
                _logger.LogWarning(
                    "Short-circuit ABORTED for JobId={JobId}: incomplete artifact coverage from source={Source} (copied={Copied}, missing={Missing}).",
                    jobId, decision.SourceJobId, copyResult.LanguagesCopied, copyResult.LanguagesMissing);
                return new RenderShortCircuitOutcome(
                    Status:               RenderShortCircuitExecutionStatus.CopyFailed,
                    JobId:                jobId,
                    SyntheticBatchId:     null,
                    SourceJobId:          decision.SourceJobId,
                    Fingerprint:          decision.Fingerprint,
                    EstimatedSavingsMs:   0,
                    ArtifactsCopied:      copyResult.LanguagesCopied,
                    ArtifactBytesCopied:  copyResult.TotalBytesCopied,
                    Reason:               copyResult.LanguagesCopied == 0
                        ? "No artifacts copied — source job's render output is missing or unreadable."
                        : $"Partial coverage — only {copyResult.LanguagesCopied} of {copyResult.LanguagesCopied + copyResult.LanguagesMissing} target languages received an artifact.");
            }
        }

        // Step 2 — atomic hit counter bump (idempotent on the cache row).
        // Best-effort: a hit-count failure must not block the short-circuit.
        try
        {
            await _cache.IncrementHitAsync(decision.Fingerprint, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Short-circuit: hit-count increment failed for fingerprint={Fp} (proceeding anyway)",
                decision.Fingerprint);
        }

        // Step 3 — synthesize a RenderReadyEvent.
        //
        // Why this works: the existing RenderReadyEventHandler (RQ.7) is
        // ALREADY idempotent and tolerant of "unknown" jobs. It flips
        // LanguageJob.VideoStatus → Completed for the JobId, then runs
        // the projector. By publishing a synthetic event we get the rest
        // of the lifecycle for free — no new state-machine code paths.
        var batchId = Guid.NewGuid();
        var nowUtc  = DateTime.UtcNow;

        var readyEvent = new RenderReadyEvent(
            JobId:          jobId,
            BatchId:        batchId,
            TotalJobs:      totalScenes,
            SuccessfulJobs: totalScenes,
            FailedJobs:     0,
            ReadyAtUtc:     nowUtc);

        var envelope = new Envelope<RenderReadyEvent>
        {
            CorrelationId = jobId,
            Headers       = new System.Collections.Generic.Dictionary<string, string>
            {
                ["x-render-source"]      = "short-circuit",
                ["x-render-fingerprint"] = decision.Fingerprint,
                ["x-render-source-job"]  = decision.SourceJobId?.ToString() ?? string.Empty,
            },
            Payload       = readyEvent,
        };

        await _bus.PublishAsync(
            RenderReadyEventHandler.Exchange,
            RenderReadyEventHandler.RoutingKey,
            envelope,
            ct).ConfigureAwait(false);

        _logger.LogInformation(
            "Short-circuit EXECUTED for JobId={JobId}: source={Source}, savings={SavingsMs}ms, syntheticBatch={BatchId}, artifacts={Copied} ({Bytes} bytes)",
            jobId, decision.SourceJobId, decision.EstimatedSavingsMs, batchId,
            copyResult.LanguagesCopied, copyResult.TotalBytesCopied);

        return new RenderShortCircuitOutcome(
            Status:               RenderShortCircuitExecutionStatus.Executed,
            JobId:                jobId,
            SyntheticBatchId:     batchId,
            SourceJobId:          decision.SourceJobId,
            Fingerprint:          decision.Fingerprint,
            EstimatedSavingsMs:   decision.EstimatedSavingsMs,
            ArtifactsCopied:      copyResult.LanguagesCopied,
            ArtifactBytesCopied:  copyResult.TotalBytesCopied,
            Reason:               decision.Reason);
    }
}
