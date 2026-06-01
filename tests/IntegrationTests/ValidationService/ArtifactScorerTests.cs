using System;
using System.Threading.Tasks;
using FluentAssertions;
using ValidationService.Scoring;
using ValidationService.Scoring.Scorers;
using Xunit;

namespace IntegrationTests.ValidationService;

/// <summary>
/// BNOS Commit 8b — locks the contract of every one of the 6 scorers
/// (master-spec §C). Real ONNX inference plugs in behind these contracts;
/// the contract — Name, Threshold, [0,1] range, determinism — is frozen here.
/// </summary>
public sealed class ArtifactScorerTests
{
    private static ArtifactScoringRequest Req(string artifactPath, string? prompt = null) =>
        new(JobId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
            NarrativePlanId: null,
            ArtifactKey: "scene-001",
            ArtifactPath: artifactPath,
            ReferencePath: "ref/style-locked.bin",
            PromptText: prompt,
            MetadataJson: null);

    public static System.Collections.Generic.IEnumerable<object[]> AllScorers()
    {
        yield return new object[] { (IArtifactScorer)new ClipScorer(),            ClipScorer.ScorerName,            ClipScorer.LockedThreshold };
        yield return new object[] { (IArtifactScorer)new InsightFaceScorer(),     InsightFaceScorer.ScorerName,     InsightFaceScorer.LockedThreshold };
        yield return new object[] { (IArtifactScorer)new SyncNetScorer(),         SyncNetScorer.ScorerName,         SyncNetScorer.LockedThreshold };
        yield return new object[] { (IArtifactScorer)new BrisqueScorer(),         BrisqueScorer.ScorerName,         BrisqueScorer.LockedThreshold };
        yield return new object[] { (IArtifactScorer)new AestheticScorer(),       AestheticScorer.ScorerName,       AestheticScorer.LockedThreshold };
        yield return new object[] { (IArtifactScorer)new PerceptualHashScorer(),  PerceptualHashScorer.ScorerName,  PerceptualHashScorer.LockedThreshold };
    }

    [Theory, MemberData(nameof(AllScorers))]
    public async Task Scorer_Returns_Score_In_Unit_Interval(IArtifactScorer scorer, string _, double __)
    {
        var result = await scorer.ScoreAsync(Req("artifacts/v1/shot-001.mp4"));

        result.Score.Should().BeInRange(0d, 1d);
        result.ArtifactKey.Should().Be("scene-001");
        result.DiagnosticsJson.Should().NotBeNullOrWhiteSpace();
    }

    [Theory, MemberData(nameof(AllScorers))]
    public async Task Scorer_Threshold_Reflects_Locked_Value(IArtifactScorer scorer, string _, double threshold)
    {
        scorer.Threshold.Should().Be(threshold);
        scorer.Threshold.Should().BeInRange(0d, 1d);

        var result = await scorer.ScoreAsync(Req("artifacts/v1/shot-001.mp4"));
        result.ThresholdMet.Should().Be(result.Score >= threshold);
    }

    [Theory, MemberData(nameof(AllScorers))]
    public async Task Scorer_Has_Stable_Name(IArtifactScorer scorer, string expectedName, double _)
    {
        scorer.Name.Should().Be(expectedName);

        var result = await scorer.ScoreAsync(Req("artifacts/v1/shot-001.mp4"));
        result.ScorerName.Should().Be(expectedName);
    }

    [Theory, MemberData(nameof(AllScorers))]
    public async Task Scorer_Is_Deterministic(IArtifactScorer scorer, string _, double __)
    {
        var req = Req("artifacts/v1/shot-001.mp4", prompt: "wide dawn over the harbour");

        var a = await scorer.ScoreAsync(req);
        var b = await scorer.ScoreAsync(req);

        b.Score.Should().Be(a.Score);
        b.ThresholdMet.Should().Be(a.ThresholdMet);
        b.DiagnosticsJson.Should().Be(a.DiagnosticsJson);
    }

    [Fact]
    public async Task Different_Scorers_Disagree_On_Same_Artifact()
    {
        var req = Req("artifacts/v1/shot-001.mp4");

        var clip = await new ClipScorer().ScoreAsync(req);
        var face = await new InsightFaceScorer().ScoreAsync(req);
        var sync = await new SyncNetScorer().ScoreAsync(req);

        // Salts differ ⇒ scores differ. Pin this so we can't accidentally make
        // every scorer return the same number.
        clip.Score.Should().NotBe(face.Score);
        face.Score.Should().NotBe(sync.Score);
        clip.Score.Should().NotBe(sync.Score);
    }

    [Fact]
    public async Task Different_Artifact_Paths_Yield_Different_Scores()
    {
        var scorer = new ClipScorer();

        var a = await scorer.ScoreAsync(Req("artifacts/v1/shot-001.mp4"));
        var b = await scorer.ScoreAsync(Req("artifacts/v1/shot-002.mp4"));

        b.Score.Should().NotBe(a.Score);
    }
}
