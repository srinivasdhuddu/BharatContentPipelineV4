// QG artefacts lint test — shape lock for the cold-start quality gate. Sister of
// FeedbackArtefactsLintTests. Verifies (a) every required file ships, (b) verdict
// aggregation is worst-wins, (c) AcceptRateJudge reads FB aggregator and gates correctly,
// (d) AudioLoudnessJudge maps LUFS → verdict, (e) StoryCoherenceJudge thresholds, (f)
// gate emits bus event exactly when overall = Block, (g) MessageCatalog has the QG row,
// (h) duplicate-dimension judges are rejected at construction.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.Feedback.V1;
using SharedLibrary.Contracts.Quality.V1;
using SharedLibrary.Contracts._Catalog;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Quality;
using Xunit;

namespace IntegrationTests;

public class QualityGateArtefactsLintTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Theory]
    [InlineData("src/SharedLibrary/Contracts/Quality/V1/QualityContracts.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Quality/IQualityGate.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Quality/AcceptRateJudge.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Quality/AudioLoudnessJudge.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Quality/StoryCoherenceJudge.cs")]
    [InlineData("src/SharedLibrary/Intelligence/Quality/CompositeQualityGate.cs")]
    public void RequiredFile_Exists(string relativePath)
    {
        var full = Path.Combine(RepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"Required QG file missing: {relativePath}");
    }

    [Fact]
    public void QualityVerdict_HasThreeLockedValues()
    {
        var values = Enum.GetValues<QualityVerdict>();
        Assert.Equal(3, values.Length);
        Assert.Equal(0, (int)QualityVerdict.Pass);
        Assert.Equal(1, (int)QualityVerdict.Warn);
        Assert.Equal(2, (int)QualityVerdict.Block);
    }

    [Fact]
    public async Task AcceptRateJudge_BlocksBelowThreshold()
    {
        var (engine, agg) = NewEngineAndAggregator();
        var jobId = Guid.NewGuid();
        const string targetKey = "char:bad";
        // 1 accept, 9 rejects → 0.1 acceptRate < 0.30
        await engine.RecordAsync(NewFeedback(jobId, FeedbackKind.AssetAccepted, targetKey));
        for (int i = 0; i < 9; i++)
            await engine.RecordAsync(NewFeedback(jobId, FeedbackKind.AssetRejected, targetKey));

        var judge = new AcceptRateJudge(agg);
        var result = await judge.JudgeAsync(NewRequest(jobId, targetKey));
        Assert.Equal(QualityVerdict.Block, result.Verdict);
        Assert.Equal(0.1, result.Score!.Value, 2);
    }

    [Fact]
    public async Task AcceptRateJudge_PassesWhenInsufficientSample()
    {
        var (engine, agg) = NewEngineAndAggregator();
        var jobId = Guid.NewGuid();
        const string targetKey = "char:new";
        await engine.RecordAsync(NewFeedback(jobId, FeedbackKind.AssetRejected, targetKey)); // 1 sample, default min=5

        var judge = new AcceptRateJudge(agg);
        var result = await judge.JudgeAsync(NewRequest(jobId, targetKey));
        Assert.Equal(QualityVerdict.Pass, result.Verdict);
        Assert.Contains("insufficient sample", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(-23.0, QualityVerdict.Pass)]
    [InlineData(-21.0, QualityVerdict.Pass)]   // ±2 boundary
    [InlineData(-20.0, QualityVerdict.Warn)]   // 3 from target
    [InlineData(-30.0, QualityVerdict.Block)]  // 7 from target
    [InlineData(-15.0, QualityVerdict.Block)]  // 8 from target
    public async Task AudioLoudnessJudge_MapsLufsToVerdict(double lufs, QualityVerdict expected)
    {
        var judge = new AudioLoudnessJudge();
        var signals = new QualitySignals(new Dictionary<string, double> { [AudioLoudnessJudge.SignalKey] = lufs });
        var req = new QualityGateRequest(Guid.NewGuid(), FeedbackTargetTypes.RenderBatch, "batch:1", signals);
        var result = await judge.JudgeAsync(req);
        Assert.Equal(expected, result.Verdict);
    }

    [Fact]
    public async Task StoryCoherenceJudge_BlocksBelowThreshold()
    {
        var judge = new StoryCoherenceJudge();
        var signals = new QualitySignals(new Dictionary<string, double> { [StoryCoherenceJudge.SignalKey] = 0.20 });
        var req = new QualityGateRequest(Guid.NewGuid(), FeedbackTargetTypes.Scene, "scene:003", signals);
        var result = await judge.JudgeAsync(req);
        Assert.Equal(QualityVerdict.Block, result.Verdict);
    }

    [Fact]
    public async Task CompositeGate_WorstVerdictWins()
    {
        var (_, agg) = NewEngineAndAggregator(); // empty aggregator → AcceptRateJudge passes
        var gate = new CompositeQualityGate(new IQualityJudge[]
        {
            new AcceptRateJudge(agg),
            new AudioLoudnessJudge(),
            new StoryCoherenceJudge(),
        });
        var signals = new QualitySignals(new Dictionary<string, double>
        {
            [AudioLoudnessJudge.SignalKey] = -23.0,    // Pass
            [StoryCoherenceJudge.SignalKey] = 0.20,    // Block
        });
        var req = new QualityGateRequest(Guid.NewGuid(), FeedbackTargetTypes.RenderBatch, "batch:42", signals);
        var outcome = await gate.EvaluateAsync(req);
        Assert.Equal(QualityVerdict.Block, outcome.OverallVerdict);
        Assert.True(outcome.IsBlocked);
        Assert.Equal(3, outcome.Checks.Count);
    }

    [Fact]
    public async Task CompositeGate_EmitsBlockedEventOnlyWhenBlocked()
    {
        var emits = new List<QualityGateBlockedEvent>();
        Func<QualityGateBlockedEvent, CancellationToken, Task> emit = (e, _) =>
        {
            emits.Add(e); return Task.CompletedTask;
        };
        var gate = new CompositeQualityGate(new IQualityJudge[] { new AudioLoudnessJudge() }, emit);

        // Pass case
        var passReq = new QualityGateRequest(Guid.NewGuid(), FeedbackTargetTypes.RenderBatch, "ok", 
            new QualitySignals(new Dictionary<string, double> { [AudioLoudnessJudge.SignalKey] = -23.0 }));
        var passOut = await gate.EvaluateAsync(passReq);
        Assert.True(passOut.IsPass);
        Assert.Empty(emits);

        // Block case
        var blockReq = new QualityGateRequest(Guid.NewGuid(), FeedbackTargetTypes.RenderBatch, "bad",
            new QualitySignals(new Dictionary<string, double> { [AudioLoudnessJudge.SignalKey] = -10.0 }));
        var blockOut = await gate.EvaluateAsync(blockReq);
        Assert.True(blockOut.IsBlocked);
        Assert.Single(emits);
        Assert.Equal("bad", emits[0].TargetKey);
        Assert.Contains(QualityDimensions.AudioLoudness, emits[0].FailedDimensions);
    }

    [Fact]
    public void CompositeGate_RejectsDuplicateDimensions()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new CompositeQualityGate(new IQualityJudge[]
            {
                new AudioLoudnessJudge(),
                new AudioLoudnessJudge(), // dup dimension
            }));
        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MessageCatalog_HasQualityGateBlockedEntry()
    {
        var entry = MessageCatalog.Entries.FirstOrDefault(e => e.Payload == typeof(QualityGateBlockedEvent));
        Assert.NotNull(entry);
        Assert.Equal("feedback.quality.blocked", entry!.RoutingKey);
        Assert.Equal("feedback", entry.Exchange);
        Assert.Equal("OrchestratorService", entry.Producer);
    }

    // ─── helpers ───────────────────────────────────────────────────────────

    private static (HeuristicFeedbackEngine engine, RollingWindowFeedbackAggregator agg) NewEngineAndAggregator()
    {
        var aggregator = new RollingWindowFeedbackAggregator();
        var engine = new HeuristicFeedbackEngine(new InMemoryFeedbackStore(), aggregator);
        return (engine, aggregator);
    }

    private static FeedbackEvent NewFeedback(Guid jobId, FeedbackKind kind, string targetKey) => new(
        EventId: Guid.NewGuid(),
        JobId: jobId,
        TargetType: FeedbackTargetTypes.Asset,
        TargetKey: targetKey,
        Kind: kind,
        Score: null,
        Reason: null,
        Actor: "operator:test",
        CreatedAtUtc: DateTime.UtcNow);

    private static QualityGateRequest NewRequest(Guid jobId, string targetKey) => new(
        JobId: jobId,
        TargetType: FeedbackTargetTypes.Asset,
        TargetKey: targetKey,
        Signals: QualitySignals.Empty);
}
