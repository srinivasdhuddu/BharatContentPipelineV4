using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests.IntelligenceService;

/// <summary>BNOS Commit 14 — pins the single-writer repository over <c>intel.AudienceTraces</c>.</summary>
public sealed class AudienceTraceRepositoryTests
{
    private static (IntelDbContext db, AudienceTraceRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new AudienceTraceRepository(db));
    }

    private static AudienceTraceEntity NewTrace(Guid planId, int step, double engagement = 0.6) => new()
    {
        NarrativePlanId    = planId,
        JobId              = Guid.NewGuid(),
        StepIndex          = step,
        CurrentTimeSeconds = step * 60,
        Engagement         = engagement,
        EmotionalResonance = 0.5,
        CognitiveLoad      = 0.4,
        Fatigue            = 0.2,
    };

    [Fact]
    public async Task AppendAsync_Persists_Stamps_Identity_And_Default_Simulator()
    {
        var (db, repo) = NewRepo();
        var planId = Guid.NewGuid();

        var saved = await repo.AppendAsync(NewTrace(planId, 0));

        saved.Id.Should().NotBe(Guid.Empty);
        saved.CreatedAt.Should().BeAfter(DateTime.UtcNow.AddSeconds(-5));
        saved.SimulatorName.Should().Be("deterministic-audience-v1");
        (await db.AudienceTraces.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_PlanId()
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewTrace(Guid.Empty, 0));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Negative_Step()
    {
        var (_, repo) = NewRepo();
        var bad = NewTrace(Guid.NewGuid(), -1);
        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public async Task AppendAsync_Rejects_OutOfRange_Engagement(double bad)
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewTrace(Guid.NewGuid(), 0, bad));
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task AppendBatch_Then_GetByPlan_Returns_Step_Ordered_Rows()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();

        var rows = new List<AudienceTraceEntity>
        {
            NewTrace(planId, 2),
            NewTrace(planId, 0),
            NewTrace(planId, 1),
        };
        var written = await repo.AppendBatchAsync(rows);
        written.Should().Be(3);

        var fetched = await repo.GetByPlanAsync(planId);
        fetched.Should().HaveCount(3);
        fetched[0].StepIndex.Should().Be(0);
        fetched[1].StepIndex.Should().Be(1);
        fetched[2].StepIndex.Should().Be(2);
    }

    [Fact]
    public async Task GetByJob_Filters_By_Job()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var jobA = Guid.NewGuid();
        var jobB = Guid.NewGuid();

        var a = NewTrace(planId, 0); a.JobId = jobA;
        var b = NewTrace(planId, 1); b.JobId = jobB;
        await repo.AppendBatchAsync(new[] { a, b });

        (await repo.GetByJobAsync(jobA)).Should().HaveCount(1);
        (await repo.GetByJobAsync(jobB)).Should().HaveCount(1);
        (await repo.GetByJobAsync(Guid.NewGuid())).Should().BeEmpty();
    }
}
