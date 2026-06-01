// BL.9 — In-process closed-loop smoke for the Blender render pipeline contract layer.
// Sister of RenderQueueClosedLoopSmokeTests + AssetIntelligenceClosedLoopSmokeTests.
//
// What this proves WITHOUT any infra (RabbitMQ / Postgres / Blender / Python worker):
//   1. BlenderJobCompletionRegistry: TCS roundtrip happy-path.
//   2. Compound key isolation: same JobId, different SceneNumber resolve independently.
//   3. Duplicate Register on same key rejected (prevents silent overwrite of a TCS).
//   4. Orphaned completion event tolerated (handler returns false, doesn't throw — restart-safety).
//   5. RabbitMqBlenderJobService publishes the canonical command then awaits the TCS;
//      a follow-up BlenderJobCompletedHandler.HandleAsync resolves the awaiter.
//   6. RabbitMqBlenderJobService propagates BlenderJobFailedException through the TCS
//      with FailureCategory + Retryable preserved — locks the structured-failure surface
//      that FallbackRenderEngine + the ML retraining loop key off.
//   7. Bus publish-failure pops the registered TCS so the SubmitAsync caller doesn't hang.
//   8. AssumeHealthyBlenderQueueProbe always returns 1.0f — locks the cold-start invariant
//      that local dev without RabbitMQ-management-API access doesn't gate on Blender being up.

using System.Collections.Concurrent;
using CinematicRenderService.Services.Blender;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.Enums;
using SharedLibrary.Messaging;
using SharedLibrary.RenderEngines.Blender;

namespace IntegrationTests;

public sealed class BlenderJobClosedLoopSmokeTests
{
    private static BlenderJobSpec NewSpec(Guid jobId, int? scene = 1) => new(
        JobId:               jobId,
        SceneNumber:         scene,
        Mode:                RenderMode.BlenderAutoDirected,
        Archetype:           BlenderArchetypes.DivineWarrior,
        Environment:         BlenderEnvironments.Battlefield,
        CameraPreset:        BlenderCameraPresets.ShoulderTrack,
        RenderIrPath:        "/media/render-ir/job.json",
        OutputMp4Path:       "/media/blender/scene.mp4",
        ProceduralIntensity: 0.7f,
        CostCeilingUsd:      1.50m);

    private static Envelope<BlenderJobCompletedEvent> CompletedEnvelope(Guid jobId, int? scene, string outPath = "/media/blender/scene.mp4") =>
        new()
        {
            CorrelationId = jobId,
            MessageType   = "blender.job.completed",
            SchemaVersion = 1,
            Payload = new BlenderJobCompletedEvent(
                JobId:              jobId,
                SceneNumber:        scene,
                OutputMp4Path:      outPath,
                ActualDuration:     TimeSpan.FromSeconds(28),
                ActualCostUsd:      0.10m,
                ProducedByEngineId: "blender-auto-directed-v1"),
        };

    private static Envelope<BlenderJobFailedEvent> FailedEnvelope(Guid jobId, int? scene, string reason, string category, bool retryable) =>
        new()
        {
            CorrelationId = jobId,
            MessageType   = "blender.job.failed",
            SchemaVersion = 1,
            Payload = new BlenderJobFailedEvent(
                JobId:           jobId,
                SceneNumber:     scene,
                FailureReason:   reason,
                FailureCategory: category,
                Retryable:       retryable),
        };

    [Fact]
    public void Registry_HappyPath_RegisterThenComplete_ResolvesAwaiter()
    {
        var registry = new BlenderJobCompletionRegistry();
        var jobId = Guid.NewGuid();

        var awaiter = registry.Register(jobId, sceneNumber: 1, ct: CancellationToken.None);
        registry.PendingCount.Should().Be(1);

        var result = new BlenderJobCompleted(jobId, 1, "/media/blender/x.mp4", TimeSpan.FromSeconds(20), 0.10m, true, null);
        var signaled = registry.TryComplete(jobId, 1, result);

        signaled.Should().BeTrue();
        registry.PendingCount.Should().Be(0);
        awaiter.IsCompletedSuccessfully.Should().BeTrue();
        awaiter.Result.OutputMp4Path.Should().Be("/media/blender/x.mp4");
    }

    [Fact]
    public void Registry_CompoundKey_SameJobId_DifferentScenes_ResolveIndependently()
    {
        var registry = new BlenderJobCompletionRegistry();
        var jobId = Guid.NewGuid();

        var s1 = registry.Register(jobId, 1, CancellationToken.None);
        var s2 = registry.Register(jobId, 2, CancellationToken.None);
        var s3 = registry.Register(jobId, 3, CancellationToken.None);
        registry.PendingCount.Should().Be(3);

        // Resolve scene 2 only — scenes 1 and 3 stay pending.
        registry.TryComplete(jobId, 2, new BlenderJobCompleted(jobId, 2, "/m/2.mp4", TimeSpan.Zero, 0m, true, null))
            .Should().BeTrue();

        s2.IsCompletedSuccessfully.Should().BeTrue();
        s1.IsCompleted.Should().BeFalse();
        s3.IsCompleted.Should().BeFalse();
        registry.PendingCount.Should().Be(2);
    }

    [Fact]
    public void Registry_DuplicateRegister_OnSameKey_Throws()
    {
        var registry = new BlenderJobCompletionRegistry();
        var jobId = Guid.NewGuid();

        _ = registry.Register(jobId, 1, CancellationToken.None);

        Action act = () => { _ = registry.Register(jobId, 1, CancellationToken.None); };
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*duplicate pending key*");
    }

    [Fact]
    public void Registry_OrphanedCompletion_ReturnsFalse_DoesNotThrow_LocksRestartSafetyInvariant()
    {
        // Models the cinematic-render restart scenario: TCS state is in-memory only (BL.10
        // ships persistent tracking).  A completion arriving for an unknown key MUST be
        // tolerated so a worker restart can't hang the next publish.
        var registry = new BlenderJobCompletionRegistry();
        var jobId = Guid.NewGuid();

        var signaled = registry.TryComplete(jobId, 1,
            new BlenderJobCompleted(jobId, 1, "/x.mp4", TimeSpan.Zero, 0m, true, null));

        signaled.Should().BeFalse();
        registry.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task SubmitAsync_HappyPath_PublishesCommand_ThenCompletedHandler_ResolvesTcs()
    {
        var bus = new RecordingBus();
        var registry = new BlenderJobCompletionRegistry();
        var service = new RabbitMqBlenderJobService(bus, registry, NullLogger<RabbitMqBlenderJobService>.Instance);
        var completedHandler = new BlenderJobCompletedHandler(registry, NullLogger<BlenderJobCompletedHandler>.Instance);

        var jobId = Guid.NewGuid();
        var submitTask = service.SubmitAsync(NewSpec(jobId, scene: 1), CancellationToken.None);

        // The publish should already have happened on the canonical exchange/key.
        bus.Published.Should().HaveCount(1);
        var pub = bus.Published[0];
        pub.Exchange.Should().Be(RabbitMqBlenderJobService.Exchange);    // "blender"
        pub.RoutingKey.Should().Be(RabbitMqBlenderJobService.RoutingKey); // "blender.render.scene.requested"
        pub.Payload.Should().BeOfType<BlenderRenderSceneCommand>()
            .Which.JobId.Should().Be(jobId);

        // Now drive the inbound completion through the handler — closes the loop.
        await completedHandler.HandleAsync(CompletedEnvelope(jobId, 1, "/media/blender/done.mp4"), CancellationToken.None);

        var result = await submitTask;
        result.JobId.Should().Be(jobId);
        result.SceneNumber.Should().Be(1);
        result.OutputMp4Path.Should().Be("/media/blender/done.mp4");
        result.Succeeded.Should().BeTrue();
        registry.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task SubmitAsync_FailedEvent_PropagatesBlenderJobFailedException_WithStructuredFailure()
    {
        var bus = new RecordingBus();
        var registry = new BlenderJobCompletionRegistry();
        var service = new RabbitMqBlenderJobService(bus, registry, NullLogger<RabbitMqBlenderJobService>.Instance);
        var failedHandler = new BlenderJobFailedHandler(registry, NullLogger<BlenderJobFailedHandler>.Instance);

        var jobId = Guid.NewGuid();
        var submitTask = service.SubmitAsync(NewSpec(jobId, scene: 5), CancellationToken.None);

        await failedHandler.HandleAsync(
            FailedEnvelope(jobId, 5, reason: "GPU OOM at frame 144", category: "resource-exhausted", retryable: false),
            CancellationToken.None);

        var act = async () => await submitTask;
        var ex = (await act.Should().ThrowAsync<BlenderJobFailedException>()).Which;
        ex.Message.Should().Be("GPU OOM at frame 144");
        ex.FailureCategory.Should().Be("resource-exhausted");
        ex.Retryable.Should().BeFalse();
        registry.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task SubmitAsync_BusPublishFailure_PopsTcs_DoesNotLeak()
    {
        var bus = new ThrowingBus();
        var registry = new BlenderJobCompletionRegistry();
        var service = new RabbitMqBlenderJobService(bus, registry, NullLogger<RabbitMqBlenderJobService>.Instance);

        var act = async () => await service.SubmitAsync(NewSpec(Guid.NewGuid()), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();

        // TCS must be cleaned up — otherwise a restart-loop of a flaky bus leaks awaiters.
        registry.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task AssumeHealthyBlenderQueueProbe_ColdStart_AlwaysReturns_1_0()
    {
        var probe = new AssumeHealthyBlenderQueueProbe();
        var h = await probe.GetHealthAsync(CancellationToken.None);
        h.Should().Be(1.0f);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test bus stubs — minimal surface, just enough for SubmitAsync's publish
    // path.  No threading, no retries, no header munging — the canonical bus
    // contracts are locked elsewhere (RabbitMqBusSmokeTests, WireSmokeTests).
    // ─────────────────────────────────────────────────────────────────────────

    private sealed record PublishedMessage(string Exchange, string RoutingKey, object Payload);

    private sealed class RecordingBus : IMessageBus
    {
        private readonly ConcurrentQueue<PublishedMessage> _msgs = new();
        public IReadOnlyList<PublishedMessage> Published => _msgs.ToArray();

        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
        {
            _msgs.Enqueue(new PublishedMessage(exchange, routingKey, envelope.Payload!));
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingBus : IMessageBus
    {
        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
            => throw new InvalidOperationException("simulated bus down");
    }
}
