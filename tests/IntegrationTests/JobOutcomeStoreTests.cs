// VL.cog.feedback — Phase H test pack: outcome persistence + cache contract.
//
// Locks the IJobOutcomeStore contract against InMemoryJobOutcomeStore (the
// reference impl). EfJobOutcomeStore is held to the same contract by the
// production wiring; a separate slim integration test boots the real
// PipelineDbContext path is intentionally out of scope here (no in-memory
// EF provider in the test deps — added in a future pass).

using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using SharedLibrary.Intelligence.VideoLab;

namespace IntegrationTests;

public sealed class JobOutcomeStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static JobOutcomeRecord Outcome(
        Guid? jobId = null,
        UserRenderIntent intent = UserRenderIntent.Parallax2_5D,
        bool succeeded = true,
        long predictedEtaMs = 60_000,
        long actualWallTimeMs = 60_000,
        DateTimeOffset? completedAt = null,
        string[]? enginesUsed = null,
        string[]? enginesFailed = null) =>
        new(
            JobId:              jobId ?? Guid.NewGuid(),
            Intent:             intent,
            FinalStage:         succeeded ? JobLifecycleStage.ExportReady : JobLifecycleStage.AssetsInFlight,
            Succeeded:          succeeded,
            PredictedEtaMs:     predictedEtaMs,
            ActualWallTimeMs:   actualWallTimeMs,
            TotalSceneCount:    4,
            BlenderSceneCount:  1,
            FallbackSceneCount: 0,
            ReuseCount:         3,
            RegenerateCount:    1,
            TotalAssetSlots:    4,
            EnginesUsed:        enginesUsed   ?? new[] { "ffmpeg-cinematic" },
            EnginesFailed:      enginesFailed ?? Array.Empty<string>(),
            CompletedAtUtc:     completedAt ?? Now);

    // ─── 1. Cold start ───────────────────────────────────────────────────

    [Fact]
    public void Cold_GetCachedPriors_ReturnsNeutral()
    {
        var store = new InMemoryJobOutcomeStore();
        var priors = store.GetCachedPriors();

        priors.TotalSampleCount.Should().Be(0);
        priors.ByIntent.Should().BeEmpty();
        priors.ByEngine.Should().BeEmpty();
        priors.GeneratedAtUtc.Should().Be(DateTimeOffset.MinValue);
    }

    // ─── 2. Append + load round-trip ─────────────────────────────────────

    [Fact]
    public async Task Append_Then_LoadRecent_RoundTrips()
    {
        var store = new InMemoryJobOutcomeStore();
        var record = Outcome();

        await store.AppendAsync(record);
        var loaded = await store.LoadRecentAsync(TimeSpan.FromDays(30), Now);

        loaded.Should().HaveCount(1);
        loaded[0].JobId.Should().Be(record.JobId);
        loaded[0].Intent.Should().Be(record.Intent);
        loaded[0].EnginesUsed.Should().BeEquivalentTo(record.EnginesUsed);
    }

    // ─── 3. Lookback filter ──────────────────────────────────────────────

    [Fact]
    public async Task LoadRecent_RespectsLookbackWindow()
    {
        var store = new InMemoryJobOutcomeStore();
        await store.AppendAsync(Outcome(completedAt: Now.AddDays(-45))); // outside 30d window
        await store.AppendAsync(Outcome(completedAt: Now.AddDays(-5)));  // inside

        var loaded = await store.LoadRecentAsync(TimeSpan.FromDays(30), Now);

        loaded.Should().HaveCount(1);
        loaded[0].CompletedAtUtc.Should().Be(Now.AddDays(-5));
    }

    // ─── 4. Idempotency on JobId ─────────────────────────────────────────

    [Fact]
    public async Task Append_SameJobId_OverwritesNotDuplicates()
    {
        var store = new InMemoryJobOutcomeStore();
        var jobId = Guid.NewGuid();

        await store.AppendAsync(Outcome(jobId: jobId, succeeded: false));
        await store.AppendAsync(Outcome(jobId: jobId, succeeded: true));

        var loaded = await store.LoadRecentAsync(TimeSpan.FromDays(30), Now);
        loaded.Should().HaveCount(1);
        loaded[0].Succeeded.Should().BeTrue();
    }

    // ─── 5. Refresh updates cache ────────────────────────────────────────

    [Fact]
    public async Task Refresh_UpdatesCache_FromAppendedRecords()
    {
        var store = new InMemoryJobOutcomeStore();
        await store.AppendAsync(Outcome());
        await store.AppendAsync(Outcome(intent: UserRenderIntent.Premium3D));

        // Before refresh: still neutral (cache hasn't been swapped).
        store.GetCachedPriors().TotalSampleCount.Should().Be(0);

        await store.RefreshCacheAsync(TimeSpan.FromDays(30), Now);

        var priors = store.GetCachedPriors();
        priors.TotalSampleCount.Should().Be(2);
        priors.ByIntent.Should().HaveCount(2);
        priors.GeneratedAtUtc.Should().Be(Now);
    }

    // ─── 6. Cache survives subsequent appends until refreshed ────────────

    [Fact]
    public async Task Append_AfterRefresh_DoesNotInvalidateCache()
    {
        var store = new InMemoryJobOutcomeStore();
        await store.AppendAsync(Outcome());
        await store.RefreshCacheAsync(TimeSpan.FromDays(30), Now);
        var snapshot = store.GetCachedPriors();
        snapshot.TotalSampleCount.Should().Be(1);

        // Append more — cache must not change until next refresh.
        await store.AppendAsync(Outcome());
        await store.AppendAsync(Outcome());

        store.GetCachedPriors().Should().BeSameAs(snapshot);
        store.GetCachedPriors().TotalSampleCount.Should().Be(1);
    }

    // ─── 7. Sort order is ascending by CompletedAtUtc ────────────────────

    [Fact]
    public async Task LoadRecent_OrdersByCompletedAtUtcAscending()
    {
        var store = new InMemoryJobOutcomeStore();
        await store.AppendAsync(Outcome(completedAt: Now.AddDays(-3)));
        await store.AppendAsync(Outcome(completedAt: Now.AddDays(-10)));
        await store.AppendAsync(Outcome(completedAt: Now.AddDays(-1)));

        var loaded = await store.LoadRecentAsync(TimeSpan.FromDays(30), Now);

        loaded.Select(r => r.CompletedAtUtc).Should().BeInAscendingOrder();
        loaded.Should().HaveCount(3);
    }

    // ─── 8. Engine priors flow through projection ────────────────────────

    [Fact]
    public async Task Refresh_ProjectsEnginePriors_FromAppendedOutcomes()
    {
        var store = new InMemoryJobOutcomeStore();
        // 5 successful runs of "ffmpeg-cinematic" → healthy
        for (var i = 0; i < 5; i++)
            await store.AppendAsync(Outcome(enginesUsed: new[] { "ffmpeg-cinematic" }));
        // 5 runs of "blender-worker", 4 failed → unhealthy (failure rate 0.80 ≥ 0.20)
        for (var i = 0; i < 5; i++)
            await store.AppendAsync(Outcome(
                succeeded:     i == 0,
                enginesUsed:   new[] { "blender-worker" },
                enginesFailed: i == 0 ? Array.Empty<string>() : new[] { "blender-worker" }));

        await store.RefreshCacheAsync(TimeSpan.FromDays(30), Now);
        var priors = store.GetCachedPriors();

        priors.ByEngine.Should().HaveCount(2);
        priors.ByEngine.Single(e => e.EngineId == "ffmpeg-cinematic").IsRecommendedHealthy.Should().BeTrue();
        priors.ByEngine.Single(e => e.EngineId == "blender-worker").IsRecommendedHealthy.Should().BeFalse();
    }

    // ─── 9. Wiring lint — IJobOutcomeStore exists in SharedLibrary ───────

    [Fact]
    public void Wiring_InterfaceLivesInSharedLibraryVideoLab()
    {
        typeof(IJobOutcomeStore).Namespace.Should().Be("SharedLibrary.Intelligence.VideoLab");
        typeof(InMemoryJobOutcomeStore).Should().Implement<IJobOutcomeStore>();
    }
}
