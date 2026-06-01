using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests.IntelligenceService;

/// <summary>
/// BNOS Commit 8b — pins the single-writer repository over
/// <c>intel.MeasuredArtifactScores</c>. ValidationService never touches the DB
/// directly per ADR-0010; everything funnels through this contract.
/// </summary>
public sealed class MeasuredArtifactScoreRepositoryTests
{
    private static (IntelDbContext db, MeasuredArtifactScoreRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new MeasuredArtifactScoreRepository(db));
    }

    private static MeasuredArtifactScoreEntity NewScore(
        Guid jobId,
        string scorer = "clip",
        string artifactKey = "scene-001",
        double score = 0.9,
        bool thresholdMet = true) =>
        new()
        {
            JobId = jobId,
            ArtifactKey = artifactKey,
            ScorerName = scorer,
            Score = score,
            ThresholdMet = thresholdMet,
        };

    [Fact]
    public async Task AppendAsync_Persists_And_Stamps_Identity()
    {
        var (db, repo) = NewRepo();
        var jobId = Guid.NewGuid();

        var saved = await repo.AppendAsync(NewScore(jobId));

        saved.Id.Should().NotBe(Guid.Empty);
        saved.MeasuredAt.Should().BeAfter(DateTime.UtcNow.AddSeconds(-5));
        saved.DiagnosticsJson.Should().Be("{}");
        (await db.MeasuredArtifactScores.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_ArtifactKey()
    {
        var (_, repo) = NewRepo();
        var bad = NewScore(Guid.NewGuid(), artifactKey: "");

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_ScorerName()
    {
        var (_, repo) = NewRepo();
        var bad = NewScore(Guid.NewGuid(), scorer: "");

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    public async Task AppendAsync_Rejects_Out_Of_Range_Score(double value)
    {
        var (_, repo) = NewRepo();
        var bad = NewScore(Guid.NewGuid(), score: value);

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task AppendBatchAsync_Inserts_All_Or_Nothing()
    {
        var (db, repo) = NewRepo();
        var jobId = Guid.NewGuid();
        var batch = new List<MeasuredArtifactScoreEntity>
        {
            NewScore(jobId, "clip"),
            NewScore(jobId, "insightface"),
            NewScore(jobId, "syncnet"),
        };

        var written = await repo.AppendBatchAsync(batch);

        written.Should().Be(3);
        (await db.MeasuredArtifactScores.CountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task AppendBatchAsync_Empty_List_Is_NoOp()
    {
        var (db, repo) = NewRepo();

        var written = await repo.AppendBatchAsync(Array.Empty<MeasuredArtifactScoreEntity>());

        written.Should().Be(0);
        (await db.MeasuredArtifactScores.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task GetByJobAsync_Returns_All_Rows_For_Job()
    {
        var (_, repo) = NewRepo();
        var jobA = Guid.NewGuid();
        var jobB = Guid.NewGuid();

        await repo.AppendBatchAsync(new[]
        {
            NewScore(jobA, "clip"),
            NewScore(jobA, "syncnet"),
            NewScore(jobB, "clip"),
        });

        var rows = await repo.GetByJobAsync(jobA);

        rows.Should().HaveCount(2);
        rows.Should().OnlyContain(r => r.JobId == jobA);
    }

    [Fact]
    public async Task GetLatestByArtifactAsync_Returns_Latest_Per_Scorer()
    {
        var (_, repo) = NewRepo();
        var jobId = Guid.NewGuid();

        // Insert two CLIP rows for the same artifact at different times — only
        // the most recent must survive the dedup.
        var older = NewScore(jobId, "clip", score: 0.50, thresholdMet: false);
        older.MeasuredAt = DateTime.UtcNow.AddMinutes(-10);
        await repo.AppendAsync(older);

        var newer = NewScore(jobId, "clip", score: 0.91, thresholdMet: true);
        newer.MeasuredAt = DateTime.UtcNow;
        await repo.AppendAsync(newer);

        // A different scorer for the same artifact also persists.
        await repo.AppendAsync(NewScore(jobId, "syncnet", score: 0.60, thresholdMet: true));

        var latest = await repo.GetLatestByArtifactAsync(jobId, "scene-001");

        latest.Should().HaveCount(2);
        latest.Single(r => r.ScorerName == "clip").Score.Should().Be(0.91);
        latest.Single(r => r.ScorerName == "syncnet").Score.Should().Be(0.60);
    }

    [Fact]
    public async Task GetLatestByArtifactAsync_Rejects_Empty_Key()
    {
        var (_, repo) = NewRepo();

        Func<Task> act = () => repo.GetLatestByArtifactAsync(Guid.NewGuid(), "");
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
