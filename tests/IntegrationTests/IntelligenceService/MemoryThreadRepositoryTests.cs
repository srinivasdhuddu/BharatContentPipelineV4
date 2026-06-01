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

/// <summary>BNOS Commit 15 — pins the single-writer repository over <c>intel.MemoryThreads</c>.</summary>
public sealed class MemoryThreadRepositoryTests
{
    private static (IntelDbContext db, MemoryThreadRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new MemoryThreadRepository(db));
    }

    private static MemoryThreadEntity NewThread(Guid planId, string name = "gun") => new()
    {
        NarrativePlanId             = planId,
        JobId                       = Guid.NewGuid(),
        Name                        = name,
        SetupNodeId                 = "n_setup",
        PayoffNodeId                = null,
        SetupTimeSeconds            = 60,
        ExpectedPayoffWindowSeconds = 600,
        Status                      = 0,
    };

    [Fact]
    public async Task AppendAsync_Persists_And_Stamps_Identity()
    {
        var (db, repo) = NewRepo();
        var planId = Guid.NewGuid();

        var saved = await repo.AppendAsync(NewThread(planId));

        saved.Id.Should().NotBe(Guid.Empty);
        saved.CreatedAt.Should().BeAfter(DateTime.UtcNow.AddSeconds(-5));
        (await db.MemoryThreads.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_PlanId()
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewThread(Guid.Empty));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AppendAsync_Rejects_Blank_Name(string name)
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewThread(Guid.NewGuid(), name));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Negative_SetupTime()
    {
        var (_, repo) = NewRepo();
        var bad = NewThread(Guid.NewGuid()); bad.SetupTimeSeconds = -1;
        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Bad_Window_And_Status()
    {
        var (_, repo) = NewRepo();
        var bad = NewThread(Guid.NewGuid()); bad.ExpectedPayoffWindowSeconds = 0;
        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();

        var bad2 = NewThread(Guid.NewGuid()); bad2.Status = 9;
        Func<Task> act2 = () => repo.AppendAsync(bad2);
        await act2.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task AppendBatch_Then_GetByPlan_Returns_SetupTime_Ordered_Rows()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var rows = new List<MemoryThreadEntity>
        {
            new() { NarrativePlanId = planId, JobId = Guid.NewGuid(), Name = "c", SetupNodeId = "s", SetupTimeSeconds = 200, Status = 0 },
            new() { NarrativePlanId = planId, JobId = Guid.NewGuid(), Name = "a", SetupNodeId = "s", SetupTimeSeconds = 0,   Status = 0 },
            new() { NarrativePlanId = planId, JobId = Guid.NewGuid(), Name = "b", SetupNodeId = "s", SetupTimeSeconds = 100, Status = 1 },
        };
        var written = await repo.AppendBatchAsync(rows);
        written.Should().Be(3);

        var fetched = await repo.GetByPlanAsync(planId);
        fetched.Should().HaveCount(3);
        fetched[0].Name.Should().Be("a");
        fetched[1].Name.Should().Be("b");
        fetched[2].Name.Should().Be("c");
    }

    [Fact]
    public async Task GetByJob_Filters_By_Job()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var jobA = Guid.NewGuid();
        var jobB = Guid.NewGuid();
        var a = NewThread(planId); a.JobId = jobA;
        var b = NewThread(planId, "key"); b.JobId = jobB;
        await repo.AppendBatchAsync(new[] { a, b });

        (await repo.GetByJobAsync(jobA)).Should().HaveCount(1);
        (await repo.GetByJobAsync(jobB)).Should().HaveCount(1);
        (await repo.GetByJobAsync(Guid.NewGuid())).Should().BeEmpty();
    }
}
