using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using ValidationService.Scoring;
using ValidationService.Scoring.Scorers;
using Xunit;

namespace IntegrationTests.ValidationService;

public sealed class ValidationOrchestratorTests
{
    private static IEnumerable<IArtifactScorer> LockedSuite() => new IArtifactScorer[]
    {
        new ClipScorer(),
        new InsightFaceScorer(),
        new SyncNetScorer(),
        new BrisqueScorer(),
        new AestheticScorer(),
        new PerceptualHashScorer(),
    };

    private static ArtifactScoringRequest Req() =>
        new(JobId: Guid.NewGuid(),
            NarrativePlanId: null,
            ArtifactKey: "scene-001",
            ArtifactPath: "artifacts/v1/shot-001.mp4",
            ReferencePath: "ref/style-locked.bin",
            PromptText: "wide dawn over the harbour",
            MetadataJson: null);

    [Fact]
    public async Task Orchestrator_Runs_All_Six_Locked_Scorers()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());

        var report = await orch.ScoreAsync(Req());

        report.Scores.Should().HaveCount(6);
        report.Scores.Select(s => s.ScorerName).Should().BeEquivalentTo(
            new[] { "clip", "insightface", "syncnet", "brisque", "aesthetic", "phash" });
    }

    [Fact]
    public async Task Orchestrator_Preserves_Registration_Order()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());

        var report = await orch.ScoreAsync(Req());

        report.Scores.Select(s => s.ScorerName).Should().Equal(
            "clip", "insightface", "syncnet", "brisque", "aesthetic", "phash");
        orch.ScorerNames.Should().Equal(
            "clip", "insightface", "syncnet", "brisque", "aesthetic", "phash");
    }

    [Fact]
    public async Task Orchestrator_AllThresholdsMet_Is_Conjunction()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());

        var report = await orch.ScoreAsync(Req());

        report.AllThresholdsMet.Should().Be(report.Scores.All(s => s.ThresholdMet));
    }

    [Fact]
    public async Task Orchestrator_Is_Deterministic()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());
        var req = Req() with { JobId = Guid.Parse("22222222-2222-2222-2222-222222222222") };

        var a = await orch.ScoreAsync(req);
        var b = await orch.ScoreAsync(req);

        b.Scores.Should().BeEquivalentTo(a.Scores);
        b.AllThresholdsMet.Should().Be(a.AllThresholdsMet);
    }

    [Fact]
    public void Orchestrator_Rejects_Empty_Scorer_List()
    {
        Action act = () => new DefaultValidationOrchestrator(Array.Empty<IArtifactScorer>());
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Orchestrator_Rejects_Duplicate_Scorer_Names()
    {
        var dupes = new IArtifactScorer[] { new ClipScorer(), new ClipScorer() };
        Action act = () => new DefaultValidationOrchestrator(dupes);
        act.Should().Throw<ArgumentException>().WithMessage("*Duplicate*");
    }

    [Fact]
    public async Task Orchestrator_Rejects_Empty_ArtifactKey()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());
        var bad = Req() with { ArtifactKey = "" };

        Func<Task> act = () => orch.ScoreAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Orchestrator_Rejects_Empty_ArtifactPath()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());
        var bad = Req() with { ArtifactPath = "" };

        Func<Task> act = () => orch.ScoreAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Orchestrator_Honours_Cancellation()
    {
        var orch = new DefaultValidationOrchestrator(LockedSuite());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Func<Task> act = () => orch.ScoreAsync(Req(), cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
