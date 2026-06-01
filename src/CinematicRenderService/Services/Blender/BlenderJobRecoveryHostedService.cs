// BL.10 — Restart-safety recovery hosted service.
//
// Runs once on `cinematic-render` startup.  Polls the Blender-job audit store
// for `Status=Pending` rows that were submitted by a prior pod incarnation
// before it died, and re-publishes their canonical commands on the bus.
//
// Crucially, recovery does NOT go through IBlenderJobService.SubmitAsync —
// SubmitAsync would Register a fresh TCS that no caller is awaiting (the
// original awaiter died with the previous pod).  Instead the recovery path
// publishes the command envelope directly; when the worker eventually
// publishes blender.job.completed/failed, the orphan-tolerant handler logs
// the orphan and the audit store flips the row to Completed/Failed.
//
// This intentionally accepts that the original caller (e.g. an HTTP request
// thread) is gone and the saga (RELI.8 RenderHandoffSaga) handles whatever
// downstream side-effects the completion would have triggered — the same
// way the saga handles the no-recovery case where the completion arrives
// for a dead awaiter.

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.Messaging;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Services.Blender;

public sealed class BlenderJobRecoveryHostedService : IHostedService
{
    public const string Exchange   = "blender";
    public const string RoutingKey = "blender.render.scene.requested";

    private readonly IBlenderJobAuditStore _audit;
    private readonly IMessageBus _bus;
    private readonly ILogger<BlenderJobRecoveryHostedService> _log;

    public BlenderJobRecoveryHostedService(
        IBlenderJobAuditStore audit,
        IMessageBus bus,
        ILogger<BlenderJobRecoveryHostedService> log)
    {
        _audit = audit;
        _bus = bus;
        _log = log;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        IReadOnlyList<BlenderJobSpec> pending;
        try
        {
            pending = await _audit.ListPendingAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Don't gate pod startup on audit-store errors — log and skip.  A
            // partially-recovered pod is better than a refusing-to-start pod.
            _log.LogError(ex, "BlenderJobRecovery: ListPendingAsync failed; skipping recovery.");
            return;
        }

        if (pending.Count == 0)
        {
            _log.LogInformation("BlenderJobRecovery: no pending jobs to recover.");
            return;
        }

        _log.LogWarning("BlenderJobRecovery: {Count} pending Blender job(s) found from a prior pod incarnation; re-publishing.", pending.Count);

        foreach (var spec in pending)
        {
            try
            {
                await PublishAsync(spec, ct).ConfigureAwait(false);
                _log.LogInformation("BlenderJobRecovery: re-published JobId={JobId} Scene={Scene}.", spec.JobId, spec.SceneNumber);
            }
            catch (Exception ex)
            {
                // One bad spec must not poison the whole recovery — log and continue.
                _log.LogError(ex, "BlenderJobRecovery: re-publish failed for JobId={JobId} Scene={Scene}.", spec.JobId, spec.SceneNumber);
            }
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private Task PublishAsync(BlenderJobSpec spec, CancellationToken ct)
    {
        var cmd = new BlenderRenderSceneCommand(
            JobId:               spec.JobId,
            SceneNumber:         spec.SceneNumber,
            Mode:                spec.Mode,
            Archetype:           spec.Archetype,
            Environment:         spec.Environment,
            CameraPreset:        spec.CameraPreset,
            RenderIrPath:        spec.RenderIrPath,
            OutputMp4Path:       spec.OutputMp4Path,
            ProceduralIntensity: spec.ProceduralIntensity,
            CostCeilingUsd:      spec.CostCeilingUsd);

        var envelope = new Envelope<BlenderRenderSceneCommand>
        {
            CorrelationId = spec.JobId,
            Payload       = cmd,
            MessageType   = RoutingKey,
            SchemaVersion = 1,
            Headers       = new Dictionary<string, string> { ["x-recovery-replay"] = "true" },
        };

        return _bus.PublishAsync(Exchange, RoutingKey, envelope, ct);
    }
}
