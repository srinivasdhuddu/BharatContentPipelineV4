// BL.2 — Handlers that close the loop on a Blender job by signaling the TCS
// in BlenderJobCompletionRegistry.  Wired via AddMessageHandler<,> in Program.cs.
//
// These handlers are intentionally tiny: pop the TCS, log, return.  All
// rendering side-effects (output MP4 already on disk) happen in the worker.

using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.Messaging;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Services.Blender;

public sealed class BlenderJobCompletedHandler : IMessageHandler<BlenderJobCompletedEvent>
{
    public const string Exchange   = "blender";
    public const string RoutingKey = "blender.job.completed";

    private readonly BlenderJobCompletionRegistry _registry;
    private readonly IBlenderJobAuditStore? _audit;
    private readonly ILogger<BlenderJobCompletedHandler> _logger;

    public BlenderJobCompletedHandler(
        BlenderJobCompletionRegistry registry,
        ILogger<BlenderJobCompletedHandler> logger,
        IBlenderJobAuditStore? audit = null)
    {
        _registry = registry;
        _audit = audit;
        _logger = logger;
    }

    public async Task HandleAsync(Envelope<BlenderJobCompletedEvent> envelope, CancellationToken ct)
    {
        var p = envelope.Payload;
        var result = new BlenderJobCompleted(
            JobId:           p.JobId,
            SceneNumber:     p.SceneNumber,
            OutputMp4Path:   p.OutputMp4Path,
            ActualDuration:  p.ActualDuration,
            ActualCostUsd:   p.ActualCostUsd,
            Succeeded:       true,
            ErrorMessage:    null);

        // BL.10: audit-store flip first so a recovery-replay completion still
        // marks the row terminal even if the in-memory TCS is gone.
        if (_audit is not null)
        {
            try { await _audit.RecordCompletedAsync(p.JobId, p.SceneNumber, result, ct).ConfigureAwait(false); }
            catch (Exception ex) { _logger.LogError(ex, "BlenderJobAudit RecordCompleted failed. JobId={JobId}", p.JobId); }
        }

        var signaled = _registry.TryComplete(p.JobId, p.SceneNumber, result);
        if (!signaled)
        {
            // Tolerate orphans: a completion may arrive after the caller cancelled,
            // or after a service restart.  Log loudly but never throw.
            _logger.LogWarning(
                "BlenderJobCompleted for unknown JobId={JobId}, Scene={Scene} — no pending TCS (orphaned).",
                p.JobId, p.SceneNumber);
        }
    }
}

public sealed class BlenderJobFailedHandler : IMessageHandler<BlenderJobFailedEvent>
{
    public const string Exchange   = "blender";
    public const string RoutingKey = "blender.job.failed";

    private readonly BlenderJobCompletionRegistry _registry;
    private readonly IBlenderJobAuditStore? _audit;
    private readonly ILogger<BlenderJobFailedHandler> _logger;

    public BlenderJobFailedHandler(
        BlenderJobCompletionRegistry registry,
        ILogger<BlenderJobFailedHandler> logger,
        IBlenderJobAuditStore? audit = null)
    {
        _registry = registry;
        _audit = audit;
        _logger = logger;
    }

    public async Task HandleAsync(Envelope<BlenderJobFailedEvent> envelope, CancellationToken ct)
    {
        var p = envelope.Payload;
        _logger.LogError(
            "Blender job failed. JobId={JobId}, Scene={Scene}, Category={Category}, Retryable={Retryable}, Reason={Reason}",
            p.JobId, p.SceneNumber, p.FailureCategory, p.Retryable, p.FailureReason);

        if (_audit is not null)
        {
            try { await _audit.RecordFailedAsync(p.JobId, p.SceneNumber, p.FailureReason, p.FailureCategory, p.Retryable, ct).ConfigureAwait(false); }
            catch (Exception ex) { _logger.LogError(ex, "BlenderJobAudit RecordFailed failed. JobId={JobId}", p.JobId); }
        }

        var ex2 = new BlenderJobFailedException(p.FailureReason, p.FailureCategory, p.Retryable);
        var signaled = _registry.TryFail(p.JobId, p.SceneNumber, ex2);
        if (!signaled)
        {
            _logger.LogWarning(
                "BlenderJobFailed for unknown JobId={JobId}, Scene={Scene} — no pending TCS (orphaned).",
                p.JobId, p.SceneNumber);
        }
    }
}

/// <summary>
/// Thrown by <c>RabbitMqBlenderJobService.SubmitAsync</c> when the worker
/// publishes <c>blender.job.failed</c>.  Carries enough structure for the
/// FallbackRenderEngine + ML head 1 retraining loop to act on it.
/// </summary>
public sealed class BlenderJobFailedException : Exception
{
    public string FailureCategory { get; }
    public bool Retryable { get; }

    public BlenderJobFailedException(string reason, string category, bool retryable)
        : base(reason)
    {
        FailureCategory = category;
        Retryable = retryable;
    }
}
