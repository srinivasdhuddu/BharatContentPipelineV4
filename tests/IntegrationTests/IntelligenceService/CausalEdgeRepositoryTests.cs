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

/// <summary>BNOS Commit 16b — pins the single-writer repository over <c>intel.CausalEdges</c>.</summary>
public sealed class CausalEdgeRepositoryTests
{
    private static (IntelDbContext db, CausalEdgeRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new CausalEdgeRepository(db));
    }

    private static CausalEdgeEntity NewEdge(Guid planId, Guid jobId, string source = "storm", string target = "h1", int depth = 0) => new()
    {
        NarrativePlanId = planId,
        JobId           = jobId,
        NodeId          = "node_1",
        SourceEntityId  = source,
        RuleName        = "nature-rattles-human",
        TargetEntityId  = target,
        EnergyDelta     = 0.0,
        StabilityDelta  = -0.2,
        AggressionDelta = 0.0,
        ReactivityDelta = 0.15,
        Depth           = depth,
    };

    [Fact]
    public async Task AppendAsync_Persists_And_Stamps_Identity()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var saved = await repo.AppendAsync(NewEdge(planId, Guid.NewGuid()));
        saved.Id.Should().NotBe(Guid.Empty);
        saved.CreatedAt.Should().BeAfter(DateTime.MinValue);
    }

    [Fact]
    public async Task AppendBatchAsync_Empty_Is_Zero()
    {
        var (_, repo) = NewRepo();
        (await repo.AppendBatchAsync(Array.Empty<CausalEdgeEntity>())).Should().Be(0);
    }

    [Fact]
    public async Task AppendBatchAsync_Persists_All()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var jobId  = Guid.NewGuid();
        var batch  = new List<CausalEdgeEntity>
        {
            NewEdge(planId, jobId, "storm", "h1", 0),
            NewEdge(planId, jobId, "dog",   "h2", 1),
        };
        (await repo.AppendBatchAsync(batch)).Should().Be(2);
    }

    [Fact]
    public async Task GetByPlan_Returns_Rows_Sorted_By_Depth_Then_Source_Then_Target()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        await repo.AppendAsync(NewEdge(planId, Guid.NewGuid(), "z", "a", 1));
        await repo.AppendAsync(NewEdge(planId, Guid.NewGuid(), "a", "m", 0));
        await repo.AppendAsync(NewEdge(planId, Guid.NewGuid(), "a", "z", 0));

        var rows = await repo.GetByPlanAsync(planId);
        rows.Select(r => $"{r.Depth}|{r.SourceEntityId}|{r.TargetEntityId}").ToArray()
            .Should().BeEquivalentTo(new[] { "0|a|m", "0|a|z", "1|z|a" }, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public async Task GetByJob_Filters_By_JobId()
    {
        var (_, repo) = NewRepo();
        var planId = Guid.NewGuid();
        var j1 = Guid.NewGuid(); var j2 = Guid.NewGuid();
        await repo.AppendAsync(NewEdge(planId, j1));
        await repo.AppendAsync(NewEdge(planId, j2));
        (await repo.GetByJobAsync(j1)).Should().HaveCount(1);
    }

    [Theory]
    [InlineData(true,  "src", "rule", "tgt", 0)] // empty plan id
    [InlineData(false, "",    "rule", "tgt", 0)] // blank source
    [InlineData(false, "src", "",     "tgt", 0)] // blank rule
    [InlineData(false, "src", "rule", "",    0)] // blank target
    [InlineData(false, "src", "rule", "tgt", -1)] // negative depth
    public async Task Validation_Rejects_Invalid_Rows(bool emptyPlan, string src, string rule, string tgt, int depth)
    {
        var (_, repo) = NewRepo();
        var e = new CausalEdgeEntity
        {
            NarrativePlanId = emptyPlan ? Guid.Empty : Guid.NewGuid(),
            JobId           = Guid.NewGuid(),
            SourceEntityId  = src,
            RuleName        = rule,
            TargetEntityId  = tgt,
            Depth           = depth,
        };
        Func<Task> act = () => repo.AppendAsync(e);
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
