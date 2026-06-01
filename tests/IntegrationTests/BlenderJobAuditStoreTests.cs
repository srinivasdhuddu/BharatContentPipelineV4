// BL.10 — Functional facts for IBlenderJobAuditStore (in-memory impl) + the
// BlenderJobRecoveryHostedService re-publish path.  Exercises the contract
// surface that EfBlenderJobAuditStore + the SQL-backed deployment honor 1:1.
//
// EF-specific persistence behavior is locked separately by
// BlenderJobAuditWiringLintTests (file-grep, sister of
// RenderQueueDurabilityWiringLintTests — the test project ships only the
// SqlServer EF provider so runtime EF testing without infra isn't possible).

using System.Collections.Concurrent;
using CinematicRenderService.Services.Blender;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SharedLibrary.Contracts.Blender.V1;
using SharedLibrary.Enums;
using SharedLibrary.Messaging;
using SharedLibrary.RenderEngines.Blender;

namespace IntegrationTests;

public sealed class BlenderJobAuditStoreTests
{
    private static BlenderJobSpec NewSpec(Guid? jobId = null, int? scene = 1) => new(
        JobId:               jobId ?? Guid.NewGuid(),
        SceneNumber:         scene,
        Mode:                RenderMode.BlenderAutoDirected,
        Archetype:           BlenderArchetypes.Sage,
        Environment:         BlenderEnvironments.Forest,
        CameraPreset:        BlenderCameraPresets.OrbitWide,
        RenderIrPath:        "/media/ir/x.json",
        OutputMp4Path:       "/media/blender/x.mp4",
        ProceduralIntensity: 0.6f,
        CostCeilingUsd:      1.00m);

    [Fact]
    public async Task NullStore_AllOperations_AreNoOps_AndListPendingReturnsEmpty()
    {
        // Locks the cold-start invariant: when no DB is configured (dev / unit-tests)
        // the audit store MUST be a transparent no-op so SubmitAsync isn't gated on it.
        var store = new NullBlenderJobAuditStore();
        await store.RecordPendingAsync(NewSpec(), CancellationToken.None);
        await store.RecordCompletedAsync(Guid.NewGuid(), 1,
            new BlenderJobCompleted(Guid.NewGuid(), 1, "/x.mp4", TimeSpan.Zero, 0m, true, null), CancellationToken.None);
        await store.RecordFailedAsync(Guid.NewGuid(), 1, "r", "c", false, CancellationToken.None);

        var pending = await store.ListPendingAsync(CancellationToken.None);
        pending.Should().BeEmpty();
    }

    [Fact]
    public async Task InMemoryStore_RecordPending_ThenListPending_ReturnsTheSpec()
    {
        var store = new InMemoryBlenderJobAuditStore();
        var spec = NewSpec(scene: 7);

        await store.RecordPendingAsync(spec, CancellationToken.None);

        var pending = await store.ListPendingAsync(CancellationToken.None);
        pending.Should().HaveCount(1);
        pending[0].JobId.Should().Be(spec.JobId);
        pending[0].SceneNumber.Should().Be(7);
        pending[0].Archetype.Should().Be(BlenderArchetypes.Sage);
    }

    [Fact]
    public async Task InMemoryStore_RecordCompleted_RemovesRowFromPendingList()
    {
        var store = new InMemoryBlenderJobAuditStore();
        var spec = NewSpec();
        await store.RecordPendingAsync(spec, CancellationToken.None);

        await store.RecordCompletedAsync(spec.JobId, spec.SceneNumber,
            new BlenderJobCompleted(spec.JobId, spec.SceneNumber, "/m/done.mp4", TimeSpan.FromSeconds(20), 0.10m, true, null),
            CancellationToken.None);

        (await store.ListPendingAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task InMemoryStore_RecordFailed_RemovesRowFromPendingList()
    {
        var store = new InMemoryBlenderJobAuditStore();
        var spec = NewSpec();
        await store.RecordPendingAsync(spec, CancellationToken.None);

        await store.RecordFailedAsync(spec.JobId, spec.SceneNumber,
            reason: "GPU OOM", category: "resource-exhausted", retryable: false,
            CancellationToken.None);

        (await store.ListPendingAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task InMemoryStore_CompoundKey_DifferentScenes_AreTrackedIndependently()
    {
        // Locks: same JobId, different SceneNumber → 2 distinct rows; completing
        // scene 1 leaves scene 2 in Pending.  Mirrors BlenderJobCompletionRegistry
        // compound-key isolation (BL.9 fact 2) at the audit-store layer.
        var store = new InMemoryBlenderJobAuditStore();
        var jobId = Guid.NewGuid();

        await store.RecordPendingAsync(NewSpec(jobId, scene: 1), CancellationToken.None);
        await store.RecordPendingAsync(NewSpec(jobId, scene: 2), CancellationToken.None);
        (await store.ListPendingAsync(CancellationToken.None)).Should().HaveCount(2);

        await store.RecordCompletedAsync(jobId, 1,
            new BlenderJobCompleted(jobId, 1, "/m/1.mp4", TimeSpan.Zero, 0m, true, null), CancellationToken.None);

        var stillPending = await store.ListPendingAsync(CancellationToken.None);
        stillPending.Should().HaveCount(1);
        stillPending[0].SceneNumber.Should().Be(2);
    }

    [Fact]
    public async Task RecoveryHostedService_WithNoPending_DoesNothing()
    {
        var bus = new RecordingBus();
        var store = new InMemoryBlenderJobAuditStore();
        var svc = new BlenderJobRecoveryHostedService(store, bus, NullLogger<BlenderJobRecoveryHostedService>.Instance);

        await svc.StartAsync(CancellationToken.None);

        bus.Published.Should().BeEmpty();
    }

    [Fact]
    public async Task RecoveryHostedService_WithPendingRows_RepublishesEachOnCanonicalRoutingKey()
    {
        // Models the cinematic-render restart scenario: 3 jobs were Submit'd by
        // the prior pod incarnation, that pod died before completion arrived.
        // New pod's startup hook MUST re-publish all 3 commands so the worker
        // sees them again (idempotency at the worker / wider-saga level handles
        // the "what if the worker had already processed one but the .completed
        // event was lost" tail).
        var store = new InMemoryBlenderJobAuditStore();
        var spec1 = NewSpec(scene: 1);
        var spec2 = NewSpec(scene: 2);
        var spec3 = NewSpec(scene: null);  // job-level submit, no scene split
        await store.RecordPendingAsync(spec1, CancellationToken.None);
        await store.RecordPendingAsync(spec2, CancellationToken.None);
        await store.RecordPendingAsync(spec3, CancellationToken.None);

        var bus = new RecordingBus();
        var svc = new BlenderJobRecoveryHostedService(store, bus, NullLogger<BlenderJobRecoveryHostedService>.Instance);

        await svc.StartAsync(CancellationToken.None);

        bus.Published.Should().HaveCount(3);
        bus.Published.Select(p => p.Exchange).Should().AllBeEquivalentTo(BlenderJobRecoveryHostedService.Exchange);
        bus.Published.Select(p => p.RoutingKey).Should().AllBeEquivalentTo(BlenderJobRecoveryHostedService.RoutingKey);
        bus.Published.Select(p => ((BlenderRenderSceneCommand)p.Payload).JobId)
           .Should().BeEquivalentTo(new[] { spec1.JobId, spec2.JobId, spec3.JobId });
    }

    [Fact]
    public async Task RecoveryHostedService_StampsRecoveryReplayHeader_SoWorkerDashboardsCanFilter()
    {
        // Locks the x-recovery-replay header — operator dashboards + the worker's
        // optional "this is a replay, skip if already produced" dedup hook depend on it.
        var store = new InMemoryBlenderJobAuditStore();
        await store.RecordPendingAsync(NewSpec(), CancellationToken.None);

        var bus = new RecordingBus();
        var svc = new BlenderJobRecoveryHostedService(store, bus, NullLogger<BlenderJobRecoveryHostedService>.Instance);
        await svc.StartAsync(CancellationToken.None);

        bus.Published.Should().HaveCount(1);
        bus.Published[0].Headers.Should().ContainKey("x-recovery-replay")
            .WhoseValue.Should().Be("true");
    }

    [Fact]
    public async Task RecoveryHostedService_AuditListThrows_DoesNotPreventStartup()
    {
        // Locks the "don't gate pod startup on a flaky audit DB" invariant —
        // a partially-recovered pod is better than a refusing-to-start pod.
        var bus = new RecordingBus();
        var svc = new BlenderJobRecoveryHostedService(new ThrowingAuditStore(), bus,
            NullLogger<BlenderJobRecoveryHostedService>.Instance);

        var act = async () => await svc.StartAsync(CancellationToken.None);
        await act.Should().NotThrowAsync();
        bus.Published.Should().BeEmpty();
    }

    [Fact]
    public async Task RecoveryHostedService_OneBadSpecPublishFails_OthersStillRepublished()
    {
        // Locks per-spec exception isolation in the recovery loop: one bad row
        // (e.g. malformed spec, transient bus error on that one delivery)
        // must not poison the rest of the recovery batch.
        var store = new InMemoryBlenderJobAuditStore();
        var poison = NewSpec();
        await store.RecordPendingAsync(poison, CancellationToken.None);
        await store.RecordPendingAsync(NewSpec(), CancellationToken.None);
        await store.RecordPendingAsync(NewSpec(), CancellationToken.None);

        var bus = new SelectivelyThrowingBus(throwForJobId: poison.JobId);
        var svc = new BlenderJobRecoveryHostedService(store, bus, NullLogger<BlenderJobRecoveryHostedService>.Instance);

        await svc.StartAsync(CancellationToken.None);

        bus.SuccessfulPublishes.Should().Be(2);   // the two non-poisoned specs published
        bus.AttemptedPublishes.Should().Be(3);    // all three were attempted
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test-local stubs — minimal IMessageBus + IBlenderJobAuditStore impls.
    // ─────────────────────────────────────────────────────────────────────────

    private sealed record PublishedMessage(string Exchange, string RoutingKey, object Payload, IReadOnlyDictionary<string, string> Headers);

    private sealed class RecordingBus : IMessageBus
    {
        private readonly ConcurrentQueue<PublishedMessage> _msgs = new();
        public IReadOnlyList<PublishedMessage> Published => _msgs.ToArray();

        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
        {
            _msgs.Enqueue(new PublishedMessage(exchange, routingKey, envelope.Payload!,
                new Dictionary<string, string>(envelope.Headers)));
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingAuditStore : IBlenderJobAuditStore
    {
        public Task RecordPendingAsync(BlenderJobSpec spec, CancellationToken ct) => Task.CompletedTask;
        public Task RecordCompletedAsync(Guid jobId, int? sceneNumber, BlenderJobCompleted result, CancellationToken ct) => Task.CompletedTask;
        public Task RecordFailedAsync(Guid jobId, int? sceneNumber, string reason, string category, bool retryable, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<BlenderJobSpec>> ListPendingAsync(CancellationToken ct)
            => throw new InvalidOperationException("simulated audit DB unreachable");
    }

    private sealed class SelectivelyThrowingBus : IMessageBus
    {
        private readonly Guid _throwForJobId;
        public int AttemptedPublishes { get; private set; }
        public int SuccessfulPublishes { get; private set; }

        public SelectivelyThrowingBus(Guid throwForJobId) => _throwForJobId = throwForJobId;

        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
        {
            AttemptedPublishes++;
            if (envelope.Payload is BlenderRenderSceneCommand cmd && cmd.JobId == _throwForJobId)
                throw new InvalidOperationException("simulated transient bus error");
            SuccessfulPublishes++;
            return Task.CompletedTask;
        }
    }
}
