using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Controllers;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.IntelligenceService;

/// <summary>BNOS Post-G5 — pins <see cref="FrontierReplayController"/>.</summary>
public sealed class FrontierReplayControllerTests
{
    private static (IntelDbContext db, NarrativeMutationRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new NarrativeMutationRepository(db));
    }

    private static NarrativeGraph EmptyGraph() => new(Array.Empty<NarrativeNode>(), Array.Empty<NarrativeEdge>());
    private static GraphVariant V(string label) => new(EmptyGraph(), label, $"d-{label}");

    private static string Encode(string winner, string dropped)
    {
        var scored = new List<(GraphVariant, MultiObjectiveScore)>
        {
            (V(winner),  MultiObjectiveScore.Create(0.8, 0.6, 0.6, 0.6, 0.6)),
            (V(dropped), MultiObjectiveScore.Create(0.2, 0.2, 0.2, 0.2, 0.2)),
        };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;
        return FrontierAuditPayload.Encode(scored, sel, "diag");
    }

    [Fact]
    public async Task GetByPlan_Returns_Replay_Summary_Skipping_Legacy_Rows()
    {
        var (db, repo) = NewRepo();
        var planId = Guid.NewGuid();

        await repo.AppendAsync(new NarrativeMutationEntity
        {
            NarrativePlanId = planId, TriggeringValidatorLabel = "clip", Strategy = "inject_conflict",
            IterationNumber = 1, DiagnosticMessage = "phash drop at 14s",  // legacy
        });
        await repo.AppendAsync(new NarrativeMutationEntity
        {
            NarrativePlanId = planId, TriggeringValidatorLabel = "clip", Strategy = "inject_conflict",
            IterationNumber = 2, DiagnosticMessage = Encode("inject_conflict", "adjust_duration"),
        });

        var controller = new FrontierReplayController(repo);
        var result = await controller.GetByPlanAsync(planId, default);

        result.Result.Should().BeOfType<OkObjectResult>();
        var summary = ((OkObjectResult)result.Result!).Value.Should().BeOfType<FrontierReplay.Summary>().Subject;
        summary.TotalRows.Should().Be(2);
        summary.ParsedRows.Should().Be(1);
        summary.SkippedRows.Should().Be(1);
        summary.Timeline.Should().ContainSingle().Which.Winner.Should().Be("inject_conflict");

        await db.DisposeAsync();
    }

    [Fact]
    public async Task GetByPlan_Empty_Plan_Returns_Empty_Summary()
    {
        var (db, repo) = NewRepo();
        var controller = new FrontierReplayController(repo);
        var result = await controller.GetByPlanAsync(Guid.NewGuid(), default);

        var summary = ((OkObjectResult)result.Result!).Value.Should().BeOfType<FrontierReplay.Summary>().Subject;
        summary.TotalRows.Should().Be(0);
        summary.Timeline.Should().BeEmpty();

        await db.DisposeAsync();
    }
}
