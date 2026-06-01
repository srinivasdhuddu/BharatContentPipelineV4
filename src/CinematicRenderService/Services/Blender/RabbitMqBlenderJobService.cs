// BL.2 — RabbitMQ-backed IBlenderJobService.
// Replaces NotWiredBlenderJobService when CinematicRenderService is started
// with the canonical bus configured.  Falls back to NotWired if the bus DI
// isn't registered (dev-mode without infra).
//
// Flow:
//   SubmitAsync(BlenderJobSpec spec, ct):
//     1. Register a TCS in BlenderJobCompletionRegistry keyed by (JobId, SceneNumber).
//     2. Publish BlenderRenderSceneCommand on exchange "blender", routing key
//        "blender.render.scene.requested".
//     3. Await the TCS (caller's ct cancels it).
//
// Completion arrives asynchronously when the BlenderWorker (BL.6) publishes
// blender.job.completed or blender.job.failed; the matching handlers in this
// folder pop the TCS and set its result/exception.

using Microsoft.Extensions.Logging;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.Messaging;
using SharedLibrary.RenderEngines.Blender;

namespace CinematicRenderService.Services.Blender;

public sealed class RabbitMqBlenderJobService : IBlenderJobService
{
    public const string Exchange   = "blender";
    public const string RoutingKey = "blender.render.scene.requested";

    private readonly IMessageBus _bus;
    private readonly BlenderJobCompletionRegistry _registry;
    private readonly IBlenderJobAuditStore? _audit;
    private readonly ILogger<RabbitMqBlenderJobService> _logger;

    public RabbitMqBlenderJobService(
        IMessageBus bus,
        BlenderJobCompletionRegistry registry,
        ILogger<RabbitMqBlenderJobService> logger,
        IBlenderJobAuditStore? audit = null)
    {
        _bus = bus;
        _registry = registry;
        _audit = audit;
        _logger = logger;
    }

    public async Task<BlenderJobCompleted> SubmitAsync(BlenderJobSpec spec, CancellationToken ct)
    {
        // Step 1: register first so a fast worker can't beat us to the result.
        var pending = _registry.Register(spec.JobId, spec.SceneNumber, ct);

        // BL.10: durable side-channel record.  Survives a pod restart so the
        // BlenderJobRecoveryHostedService can re-publish on startup.  Failures
        // here MUST NOT block submit — the in-process TCS is still authoritative
        // for the current pod's lifetime.
        if (_audit is not null)
        {
            try { await _audit.RecordPendingAsync(spec, ct).ConfigureAwait(false); }
            catch (Exception auditEx) { _logger.LogError(auditEx, "BlenderJobAudit RecordPending failed (continuing). JobId={JobId}", spec.JobId); }
        }

        // Step 2: publish the canonical command envelope.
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
            Payload = cmd,
            MessageType = RoutingKey,
            SchemaVersion = 1,
        };

        try
        {
            await _bus.PublishAsync(Exchange, RoutingKey, envelope, ct).ConfigureAwait(false);
            _logger.LogInformation(
                "Blender job submitted. JobId={JobId}, Scene={Scene}, Mode={Mode}, Archetype={Archetype}, Env={Env}, Camera={Camera}",
                spec.JobId, spec.SceneNumber, spec.Mode, spec.Archetype, spec.Environment, spec.CameraPreset);
        }
        catch
        {
            // Publishing failed — pop the TCS so we don't leak it.
            _registry.TryFail(spec.JobId, spec.SceneNumber, new InvalidOperationException("Bus publish failed."));
            throw;
        }

        // Step 3: await completion.  The matching BlenderJobCompleted/Failed
        // handler will pop the TCS we registered above.
        return await pending.ConfigureAwait(false);
    }
}
