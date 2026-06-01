// VL.cog.shortcircuit.exec — Innovation 4.5b test pack: lifecycle-gate skip executor.
//
// Locks the executor's contract:
//
//   1. Approved verdict ⇒ EXECUTES (cache hit++, RenderReadyEvent published
//      on the canonical render exchange / routing key, synthetic batch id
//      returned, savings/source surfaced).
//   2. Non-Approved verdict ⇒ SKIPS (no bus publish, no hit increment).
//   3. Cache hit-counter increment failure does NOT block the publish —
//      the lifecycle gate is more important than telemetry.
//   4. Synthetic envelope carries the right correlation id + provenance
//      headers (x-render-source / x-render-fingerprint / x-render-source-job).
//   5. RenderReadyEvent fields are correctly synthesized from totalScenes
//      (TotalJobs == SuccessfulJobs == totalScenes, FailedJobs == 0).
//   6. Input guards: empty jobId, null decision, negative totalScenes throw.
//   7. Wiring lint: type lives in OrchestratorService.Services + status enum
//      ordinals are pinned (SkippedNotApproved=0, Executed=1).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.MessageHandlers.Render;
using OrchestratorService.Services;
using SharedLibrary.Contracts.Render.V1;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Messaging;

namespace IntegrationTests;

public sealed class RenderShortCircuitExecutorTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid SourceJobId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private const string Fp = "deadbeef" + "cafebabe" + "00000000" + "11111111"
                            + "22222222" + "33333333" + "44444444" + "55555555";

    // ─── 1. Approved → executes the full short-circuit ───────────────────

    [Fact]
    public async Task ExecuteAsync_ApprovedDecision_PublishesRenderReadyAndBumpsHitCount()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var jobId = Guid.NewGuid();
        var decision = Approved(savings: 60_000);

        var outcome = await sut.ExecuteAsync(jobId, decision, totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.Executed);
        outcome.JobId.Should().Be(jobId);
        outcome.SyntheticBatchId.Should().NotBeNull().And.NotBe(Guid.Empty);
        outcome.SourceJobId.Should().Be(SourceJobId);
        outcome.Fingerprint.Should().Be(Fp);
        outcome.EstimatedSavingsMs.Should().Be(60_000);

        // Bus published exactly one envelope on the right exchange + routing key.
        bus.Published.Should().HaveCount(1);
        var msg = bus.Published[0];
        msg.Exchange.Should().Be(RenderReadyEventHandler.Exchange);
        msg.RoutingKey.Should().Be(RenderReadyEventHandler.RoutingKey);

        // Cache hit++ landed.
        var entry = await cache.GetAsync(Fp);
        entry!.HitCount.Should().Be(1);
    }

    // ─── 2. Synthesized RenderReadyEvent is shaped correctly ─────────────

    [Fact]
    public async Task ExecuteAsync_SynthesizedReadyEvent_HasCorrectFields()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var jobId = Guid.NewGuid();
        await sut.ExecuteAsync(jobId, Approved(), totalScenes: 7);

        var payload = bus.Published[0].Payload.Should().BeOfType<RenderReadyEvent>().Subject;
        payload.JobId.Should().Be(jobId);
        payload.BatchId.Should().NotBe(Guid.Empty);
        payload.TotalJobs.Should().Be(7);
        payload.SuccessfulJobs.Should().Be(7);
        payload.FailedJobs.Should().Be(0);
        payload.ReadyAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    // ─── 3. Envelope provenance headers carried ──────────────────────────

    [Fact]
    public async Task ExecuteAsync_Envelope_CarriesCorrelationIdAndProvenanceHeaders()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new HeaderRecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var jobId = Guid.NewGuid();
        await sut.ExecuteAsync(jobId, Approved(), totalScenes: 3);

        bus.LastEnvelopeMeta.Should().NotBeNull();
        var meta = bus.LastEnvelopeMeta!.Value;
        meta.CorrelationId.Should().Be(jobId);
        meta.Headers.Should().ContainKey("x-render-source").WhoseValue.Should().Be("short-circuit");
        meta.Headers.Should().ContainKey("x-render-fingerprint").WhoseValue.Should().Be(Fp);
        meta.Headers.Should().ContainKey("x-render-source-job").WhoseValue.Should().Be(SourceJobId.ToString());
    }

    // ─── 4. Non-Approved verdict ⇒ no side effects ──────────────────────

    [Fact]
    public async Task ExecuteAsync_NoCacheHitVerdict_DoesNotPublishOrIncrement()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var decision = new RenderShortCircuitDecision(
            RenderShortCircuitVerdict.NoCacheHit, Fp, null, null, null, 0, "no hit");

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), decision, totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.SkippedNotApproved);
        outcome.SyntheticBatchId.Should().BeNull();
        outcome.EstimatedSavingsMs.Should().Be(0);
        bus.Published.Should().BeEmpty();
        var entry = await cache.GetAsync(Fp);
        entry!.HitCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_BlockedByStaleness_DoesNotPublishOrIncrement()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var decision = new RenderShortCircuitDecision(
            RenderShortCircuitVerdict.BlockedByStaleness, Fp, SourceJobId,
            Now.AddDays(-30), 60_000, 0, "stale");

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), decision, totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.SkippedNotApproved);
        bus.Published.Should().BeEmpty();
        (await cache.GetAsync(Fp))!.HitCount.Should().Be(0);
    }

    // ─── 5. Hit-count failure does not block the publish ─────────────────

    [Fact]
    public async Task ExecuteAsync_HitIncrementThrows_StillPublishesAndReportsExecuted()
    {
        var cache = new ThrowingHitIncrementCache();
        var bus = new RecordingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 4);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.Executed);
        bus.Published.Should().HaveCount(1);
    }

    // ─── 6. Bus failure DOES surface (the lifecycle event is critical) ───

    [Fact]
    public async Task ExecuteAsync_BusThrows_PropagatesException()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new ThrowingBus();
        var sut = new RenderShortCircuitExecutor(cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance);

        await FluentActions.Invoking(() =>
                sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 5))
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*simulated bus down*");
    }

    // ─── 7. Input guards ────────────────────────────────────────────────

    [Fact]
    public async Task ExecuteAsync_NullDecision_Throws()
    {
        var sut = new RenderShortCircuitExecutor(
            new InMemoryRenderOutputCacheStore(),
            new RecordingBus(),
            NullLogger<RenderShortCircuitExecutor>.Instance);

        await FluentActions.Invoking(() => sut.ExecuteAsync(Guid.NewGuid(), null!, 5))
            .Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ExecuteAsync_EmptyJobId_Throws()
    {
        var sut = new RenderShortCircuitExecutor(
            new InMemoryRenderOutputCacheStore(),
            new RecordingBus(),
            NullLogger<RenderShortCircuitExecutor>.Instance);

        await FluentActions.Invoking(() => sut.ExecuteAsync(Guid.Empty, Approved(), 5))
            .Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ExecuteAsync_NegativeTotalScenes_Throws()
    {
        var sut = new RenderShortCircuitExecutor(
            new InMemoryRenderOutputCacheStore(),
            new RecordingBus(),
            NullLogger<RenderShortCircuitExecutor>.Instance);

        await FluentActions.Invoking(() => sut.ExecuteAsync(Guid.NewGuid(), Approved(), -1))
            .Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // ─── 8. Lint: namespace + stable enum ordinals ──────────────────────

    [Fact]
    public void Wiring_TypeLivesInOrchestratorServicesAndOrdinalsArePinned()
    {
        typeof(RenderShortCircuitExecutor).Namespace
            .Should().Be("OrchestratorService.Services");
        typeof(IRenderShortCircuitExecutor).Namespace
            .Should().Be("OrchestratorService.Services");
        typeof(RenderShortCircuitOutcome).Namespace
            .Should().Be("OrchestratorService.Services");

        ((int)RenderShortCircuitExecutionStatus.SkippedNotApproved).Should().Be(0);
        ((int)RenderShortCircuitExecutionStatus.Executed).Should().Be(1);
        ((int)RenderShortCircuitExecutionStatus.CopyFailed).Should().Be(2);
    }

    // ─── 9. Innovation 4.5c — copier-path coverage ───────────────────────

    [Fact]
    public async Task ExecuteAsync_CopierThrows_ReturnsCopyFailedAndDoesNotPublish()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var copier = new ThrowingCopier();
        var sut = new RenderShortCircuitExecutor(
            cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance, copier);

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.CopyFailed);
        outcome.SyntheticBatchId.Should().BeNull();
        outcome.ArtifactsCopied.Should().Be(0);
        outcome.ArtifactBytesCopied.Should().Be(0);
        bus.Published.Should().BeEmpty();
        (await cache.GetAsync(Fp))!.HitCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_CopierReturnsNoArtifacts_ReturnsCopyFailedAndDoesNotPublish()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var copier = new FakeCopier(RenderArtifactCopyResult.Empty);
        var sut = new RenderShortCircuitExecutor(
            cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance, copier);

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.CopyFailed);
        outcome.ArtifactsCopied.Should().Be(0);
        bus.Published.Should().BeEmpty();
        (await cache.GetAsync(Fp))!.HitCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_CopierSucceeds_OutcomeCarriesArtifactCounts()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        var copier = new FakeCopier(new RenderArtifactCopyResult(
            LanguagesCopied: 3,
            TotalBytesCopied: 12_345,
            AnyArtifactsCopied: true,
            LanguagesMissing: 0,
            IsCompleteCoverage: true));
        var sut = new RenderShortCircuitExecutor(
            cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance, copier);

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.Executed);
        outcome.ArtifactsCopied.Should().Be(3);
        outcome.ArtifactBytesCopied.Should().Be(12_345);
        bus.Published.Should().HaveCount(1);
        copier.LastSourceJobId.Should().Be(SourceJobId);
        copier.LastTargetJobId.Should().NotBe(Guid.Empty);
    }

    // ─── 10. Innovation 4.5d — partial coverage gate ─────────────────────

    [Fact]
    public async Task ExecuteAsync_CopierPartialCoverage_ReturnsCopyFailedAndDoesNotPublish()
    {
        var cache = new InMemoryRenderOutputCacheStore();
        await cache.SaveAsync(MakeEntry(), CancellationToken.None);
        var bus = new RecordingBus();
        // 1 of 2 target languages got an MP4 — must abort.
        var copier = new FakeCopier(new RenderArtifactCopyResult(
            LanguagesCopied: 1,
            TotalBytesCopied: 100,
            AnyArtifactsCopied: true,
            LanguagesMissing: 1,
            IsCompleteCoverage: false));
        var sut = new RenderShortCircuitExecutor(
            cache, bus, NullLogger<RenderShortCircuitExecutor>.Instance, copier);

        var outcome = await sut.ExecuteAsync(Guid.NewGuid(), Approved(), totalScenes: 5);

        outcome.Status.Should().Be(RenderShortCircuitExecutionStatus.CopyFailed);
        outcome.SyntheticBatchId.Should().BeNull();
        outcome.ArtifactsCopied.Should().Be(1);             // forensics: how many DID copy
        outcome.ArtifactBytesCopied.Should().Be(100);
        outcome.Reason.Should().Contain("Partial coverage");
        bus.Published.Should().BeEmpty();
        (await cache.GetAsync(Fp))!.HitCount.Should().Be(0);
    }

    // ─── helpers ─────────────────────────────────────────────────────────

    private static RenderOutputCacheEntry MakeEntry() => new(
        Fingerprint:      Fp,
        SourceJobId:      SourceJobId,
        ScriptHash:       "h-test",
        Intent:           UserRenderIntent.Parallax2_5D,
        DominantMode:     SharedLibrary.Enums.RenderMode.Parallax2_5D,
        TotalSceneCount:  3,
        ActualWallTimeMs: 55_000,
        CompletedAtUtc:   Now.AddHours(-2),
        HitCount:         0);

    private static RenderShortCircuitDecision Approved(long savings = 59_500) =>
        new(
            Verdict:                RenderShortCircuitVerdict.Approved,
            Fingerprint:            Fp,
            SourceJobId:            SourceJobId,
            CachedAtUtc:            Now.AddHours(-2),
            CachedActualWallTimeMs: 55_000,
            EstimatedSavingsMs:     savings,
            Reason:                 $"Cache hit, savings={savings}ms");

    // ─── fakes ───────────────────────────────────────────────────────────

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

    private sealed class HeaderRecordingBus : IMessageBus
    {
        public (Guid CorrelationId, IReadOnlyDictionary<string, string> Headers)? LastEnvelopeMeta { get; private set; }

        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
        {
            LastEnvelopeMeta = (envelope.CorrelationId,
                envelope.Headers.ToDictionary(kv => kv.Key, kv => kv.Value));
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingBus : IMessageBus
    {
        public Task PublishAsync<T>(string exchange, string routingKey, Envelope<T> envelope, CancellationToken ct = default)
            where T : class
            => throw new InvalidOperationException("simulated bus down");
    }

    /// <summary>Cache that fails IncrementHitAsync but succeeds Get/Save.</summary>
    private sealed class ThrowingHitIncrementCache : IRenderOutputCacheStore
    {
        public Task SaveAsync(RenderOutputCacheEntry entry, CancellationToken ct = default) => Task.CompletedTask;
        public Task<RenderOutputCacheEntry?> GetAsync(string fingerprint, CancellationToken ct = default)
            => Task.FromResult<RenderOutputCacheEntry?>(null);
        public Task IncrementHitAsync(string fingerprint, CancellationToken ct = default)
            => throw new InvalidOperationException("simulated cache outage");
    }

    private sealed class FakeCopier : IRenderArtifactCopier
    {
        private readonly RenderArtifactCopyResult _result;
        public Guid LastSourceJobId { get; private set; }
        public Guid LastTargetJobId { get; private set; }
        public FakeCopier(RenderArtifactCopyResult result) => _result = result;
        public Task<RenderArtifactCopyResult> CopyAsync(Guid sourceJobId, Guid targetJobId, CancellationToken ct = default)
        {
            LastSourceJobId = sourceJobId;
            LastTargetJobId = targetJobId;
            return Task.FromResult(_result);
        }
    }

    private sealed class ThrowingCopier : IRenderArtifactCopier
    {
        public Task<RenderArtifactCopyResult> CopyAsync(Guid sourceJobId, Guid targetJobId, CancellationToken ct = default)
            => throw new InvalidOperationException("simulated copier failure");
    }
}
