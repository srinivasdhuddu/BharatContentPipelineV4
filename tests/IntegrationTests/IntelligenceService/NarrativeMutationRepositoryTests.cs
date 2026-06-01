using System;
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
/// BNOS Commit 8c — pins the single-writer audit-trail repository over
/// <c>intel.NarrativeMutations</c>. NarrativeService funnels every applied
/// mutation through this contract per ADR-0010.
/// </summary>
public sealed class NarrativeMutationRepositoryTests
{
    private static (IntelDbContext db, NarrativeMutationRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new NarrativeMutationRepository(db));
    }

    private static NarrativeMutationEntity Sample(
        Guid? planId = null,
        string label = "tension-collapse",
        string strategy = "inject-conflict-node",
        int iteration = 1) =>
        new()
        {
            NarrativePlanId = planId ?? Guid.NewGuid(),
            TriggeringValidatorLabel = label,
            Strategy = strategy,
            IterationNumber = iteration,
        };

    [Fact]
    public async Task AppendAsync_Persists_And_Stamps_Identity_And_CreatedAt()
    {
        var (db, repo) = NewRepo();

        var saved = await repo.AppendAsync(Sample());

        saved.Id.Should().NotBe(Guid.Empty);
        saved.CreatedAt.Should().BeAfter(DateTime.UtcNow.AddSeconds(-5));
        (await db.NarrativeMutations.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_PlanId()
    {
        var (_, repo) = NewRepo();
        var bad = Sample(planId: Guid.Empty);

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_ValidatorLabel()
    {
        var (_, repo) = NewRepo();
        var bad = Sample(label: "");

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_Strategy()
    {
        var (_, repo) = NewRepo();
        var bad = Sample(strategy: "");

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Negative_Iteration()
    {
        var (_, repo) = NewRepo();
        var bad = Sample(iteration: -1);

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task GetByPlanAsync_Orders_By_Iteration_Then_CreatedAt()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();

        await repo.AppendAsync(Sample(planId, iteration: 2));
        await repo.AppendAsync(Sample(planId, iteration: 0));
        await repo.AppendAsync(Sample(planId, iteration: 1));

        var rows = await repo.GetByPlanAsync(planId);

        rows.Select(r => r.IterationNumber).Should().Equal(0, 1, 2);
    }

    [Fact]
    public async Task GetByPlanAsync_Filters_By_Plan()
    {
        var (_, repo) = NewRepo();
        var planA = Guid.NewGuid();
        var planB = Guid.NewGuid();

        await repo.AppendAsync(Sample(planA, iteration: 0));
        await repo.AppendAsync(Sample(planA, iteration: 1));
        await repo.AppendAsync(Sample(planB, iteration: 0));

        var rows = await repo.GetByPlanAsync(planA);

        rows.Should().HaveCount(2);
        rows.Should().OnlyContain(r => r.NarrativePlanId == planA);
    }
}
