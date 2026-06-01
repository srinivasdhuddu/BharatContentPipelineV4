using System;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests.IntelligenceService;

/// <summary>
/// BNOS Commit 13 — pins the single-writer repository over <c>intel.IntentConstraints</c>.
/// Upstream services persist intent here per ADR-0010; the VM and downstream services
/// read it back through the same surface.
/// </summary>
public sealed class IntentConstraintsRepositoryTests
{
    private static (IntelDbContext db, IntentConstraintsRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new IntentConstraintsRepository(db));
    }

    private static IntentConstraintsEntity NewIntent(
        Guid planId,
        double stakes = 0.85,
        double urgency = 0.60,
        double weight = 0.75) =>
        new()
        {
            NarrativePlanId = planId,
            Theme = "loyalty over ambition",
            CoreConflict = "loyal son vs. usurping uncle",
            StakesLevel = stakes,
            Urgency = urgency,
            EmotionalWeight = weight,
        };

    [Fact]
    public async Task AppendAsync_Persists_And_Stamps_Identity()
    {
        var (db, repo) = NewRepo();
        var planId = Guid.NewGuid();

        var saved = await repo.AppendAsync(NewIntent(planId));

        saved.Id.Should().NotBe(Guid.Empty);
        saved.CreatedAt.Should().BeAfter(DateTime.UtcNow.AddSeconds(-5));
        (await db.IntentConstraints.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_Rejects_Empty_PlanId()
    {
        var (_, repo) = NewRepo();
        var bad = NewIntent(Guid.Empty);

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Blank_Theme()
    {
        var (_, repo) = NewRepo();
        var bad = NewIntent(Guid.NewGuid());
        bad.Theme = "  ";

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task AppendAsync_Rejects_Blank_CoreConflict()
    {
        var (_, repo) = NewRepo();
        var bad = NewIntent(Guid.NewGuid());
        bad.CoreConflict = string.Empty;

        Func<Task> act = () => repo.AppendAsync(bad);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public async Task AppendAsync_Rejects_OutOfRange_StakesLevel(double bad)
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewIntent(Guid.NewGuid(), stakes: bad));
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(2.0)]
    public async Task AppendAsync_Rejects_OutOfRange_Urgency(double bad)
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewIntent(Guid.NewGuid(), urgency: bad));
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(1.5)]
    public async Task AppendAsync_Rejects_OutOfRange_EmotionalWeight(double bad)
    {
        var (_, repo) = NewRepo();
        Func<Task> act = () => repo.AppendAsync(NewIntent(Guid.NewGuid(), weight: bad));
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task GetByPlanAsync_Returns_All_Rows_For_Plan_In_CreatedAt_Order()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();

        await repo.AppendAsync(NewIntent(planId, stakes: 0.5));
        await Task.Delay(5);
        await repo.AppendAsync(NewIntent(planId, stakes: 0.7));
        await Task.Delay(5);
        await repo.AppendAsync(NewIntent(Guid.NewGuid(), stakes: 0.9)); // different plan

        var rows = await repo.GetByPlanAsync(planId);

        rows.Should().HaveCount(2);
        rows[0].StakesLevel.Should().Be(0.5);
        rows[1].StakesLevel.Should().Be(0.7);
    }

    [Fact]
    public async Task GetLatestByPlanAsync_Returns_Most_Recent_Or_Null()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();

        (await repo.GetLatestByPlanAsync(planId)).Should().BeNull();

        await repo.AppendAsync(NewIntent(planId, stakes: 0.4));
        await Task.Delay(5);
        var second = await repo.AppendAsync(NewIntent(planId, stakes: 0.95));

        var latest = await repo.GetLatestByPlanAsync(planId);
        latest.Should().NotBeNull();
        latest!.Id.Should().Be(second.Id);
        latest.StakesLevel.Should().Be(0.95);
    }
}
