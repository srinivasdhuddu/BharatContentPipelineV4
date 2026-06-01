// FB artefacts lint test — shape lock for the cold-start feedback loop. Sister of
// RenderQueueArtefactsLintTests. Verifies (a) every required file ships, (b) the store
// is idempotent on EventId, (c) the rolling-window aggregator computes accept-rate
// correctly, (d) the engine emits the bus event exactly once on first insert, (e)
// MessageCatalog has the FB row on the feedback exchange, (f) FeedbackKind is locked.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Intelligence.Feedback;
using Xunit;

namespace IntegrationTests;

public class FeedbackArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Contracts/Feedback/V1/FeedbackContracts.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Feedback/IFeedbackEngine.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Feedback/InMemoryFeedbackStore.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Feedback/RollingWindowFeedbackAggregator.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Feedback/HeuristicFeedbackEngine.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required FB file missing: {relativePath}");
    }

    [Fact]
    public void FeedbackKind_HasSixLockedValues()
    {
        var values = Enum.GetValues<FeedbackKind>();
        Assert.Equal(6, values.Length);
        Assert.Contains(FeedbackKind.AssetAccepted, values);
        Assert.Contains(FeedbackKind.AssetRejected, values);
        Assert.Contains(FeedbackKind.RenderApproved, values);
        Assert.Contains(FeedbackKind.RenderRejected, values);
        Assert.Contains(FeedbackKind.UserEdit, values);
        Assert.Contains(FeedbackKind.QualityScore, values);
    }

    [Fact]
    public async Task Store_IsIdempotentOnEventId()
    {
        var store = new InMemoryFeedbackStore();
        var evt = MakeEvt(FeedbackKind.AssetAccepted);

        var first = await store.AppendAsync(evt);
        var second = await store.AppendAsync(evt); // same EventId

        Assert.True(first);
        Assert.False(second);

        var hits = await store.ListByJobAsync(evt.JobId);
        Assert.Single(hits);
    }

    [Fact]
    public async Task Aggregator_ComputesAcceptRateCorrectly()
    {
        var agg = new RollingWindowFeedbackAggregator(windowSize: 100);
        var jobId = Guid.NewGuid();
        const string targetType = FeedbackTargetTypes.Asset;
        const string targetKey = "char:hero";

        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetAccepted, jobId, targetType, targetKey));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetAccepted, jobId, targetType, targetKey));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetAccepted, jobId, targetType, targetKey));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetRejected, jobId, targetType, targetKey));

        var snapshot = await agg.GetAsync(targetType, targetKey);
        Assert.NotNull(snapshot);
        Assert.Equal(4, snapshot!.TotalEvents);
        Assert.Equal(3, snapshot.Accepts);
        Assert.Equal(1, snapshot.Rejects);
        Assert.Equal(0.75, snapshot.AcceptRate);
        Assert.Null(snapshot.MeanQualityScore); // no QualityScore events
    }

    [Fact]
    public async Task Aggregator_AveragesQualityScores()
    {
        var agg = new RollingWindowFeedbackAggregator();
        var jobId = Guid.NewGuid();
        await agg.ApplyAsync(MakeEvt(FeedbackKind.QualityScore, jobId, score: 0.8));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.QualityScore, jobId, score: 0.6));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.QualityScore, jobId, score: 1.0));
        var snap = await agg.GetAsync(FeedbackTargetTypes.Asset, "char:hero");
        Assert.NotNull(snap);
        Assert.NotNull(snap!.MeanQualityScore);
        Assert.Equal(0.8, snap.MeanQualityScore!.Value, 3);
    }

    [Fact]
    public async Task Aggregator_ListWorstAsync_OrdersByAcceptRateAscending()
    {
        var agg = new RollingWindowFeedbackAggregator();
        var jobId = Guid.NewGuid();

        // hero: 1 accept, 0 reject → 1.0
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetAccepted, jobId, targetKey: "char:hero"));
        // villain: 0 accept, 2 reject → 0.0
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetRejected, jobId, targetKey: "char:villain"));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetRejected, jobId, targetKey: "char:villain"));
        // sidekick: 1 accept, 1 reject → 0.5
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetAccepted, jobId, targetKey: "char:sidekick"));
        await agg.ApplyAsync(MakeEvt(FeedbackKind.AssetRejected, jobId, targetKey: "char:sidekick"));

        var worst = await agg.ListWorstAsync(FeedbackTargetTypes.Asset, take: 5);
        Assert.Equal(3, worst.Count);
        Assert.Equal("char:villain", worst[0].TargetKey);
        Assert.Equal("char:sidekick", worst[1].TargetKey);
        Assert.Equal("char:hero", worst[2].TargetKey);
    }

    [Fact]
    public async Task Engine_EmitsBusEventExactlyOnce_OnFirstInsert()
    {
        var emits = new List<LabFeedbackEmittedEvent>();
        Func<LabFeedbackEmittedEvent, CancellationToken, Task> emit = (e, _) =>
        {
            emits.Add(e); return Task.CompletedTask;
        };
        var engine = new HeuristicFeedbackEngine(
            new InMemoryFeedbackStore(),
            new RollingWindowFeedbackAggregator(),
            emit);

        var evt = MakeEvt(FeedbackKind.RenderApproved);
        var firstAgg = await engine.RecordAsync(evt);
        var dupAgg = await engine.RecordAsync(evt); // duplicate EventId

        Assert.NotNull(firstAgg);
        Assert.Null(dupAgg);
        Assert.Single(emits);
        Assert.Equal(evt.EventId, emits[0].EventId);
        Assert.Equal(FeedbackKind.RenderApproved, emits[0].Kind);
    }

    [Fact]
    public void MessageCatalog_HasFeedbackEmittedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(LabFeedbackEmittedEvent));
        Assert.NotNull(entry);
        Assert.Equal("feedback.lab.emitted", entry!.RoutingKey);
        Assert.Equal("feedback", entry.Exchange);
        Assert.Contains("OrchestratorService", entry.Consumers);
    }

    [Fact]
    public void MessageCatalog_FeedbackExchange_IsDeclared()
    {
        Assert.Equal("feedback", MessageCatalog.Exchanges.Feedback);
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private static FeedbackEvent MakeEvt(
        FeedbackKind kind,
        Guid? jobId = null,
        string targetType = FeedbackTargetTypes.Asset,
        string targetKey = "char:hero",
        double? score = null) => new(
            EventId: Guid.NewGuid(),
            JobId: jobId ?? Guid.NewGuid(),
            TargetType: targetType,
            TargetKey: targetKey,
            Kind: kind,
            Score: score,
            Reason: null,
            Actor: "operator:test",
            CreatedAtUtc: DateTime.UtcNow);
}
