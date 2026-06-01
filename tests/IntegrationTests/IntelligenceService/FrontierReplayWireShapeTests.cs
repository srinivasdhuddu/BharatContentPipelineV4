using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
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

/// <summary>
/// BNOS Phase I §H-3 — pins the JSON wire shape FrontierReplayController
/// emits, so the Angular <c>FrontierTimelineLensComponent</c>
/// (<c>FrontierTimelineSummaryView</c>) interface stays in lockstep with
/// the C# <see cref="FrontierReplay.Summary"/> contract.
///
/// Any drift in property naming between C# and the camelCase JSON the
/// browser consumes must trip these tests, not show up as a runtime
/// silent-empty lens.
/// </summary>
public sealed class FrontierReplayWireShapeTests
{
    private static readonly JsonSerializerOptions CamelCase = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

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
    public async Task Summary_Serialises_With_CamelCase_Keys_The_Angular_Lens_Reads()
    {
        var (db, repo) = NewRepo();
        var planId = Guid.NewGuid();
        await repo.AppendAsync(new NarrativeMutationEntity
        {
            NarrativePlanId        = planId,
            TriggeringValidatorLabel = "clip",
            Strategy               = "inject_conflict",
            IterationNumber        = 1,
            DiagnosticMessage      = Encode("inject_conflict", "adjust_duration"),
        });

        var controller = new FrontierReplayController(repo);
        var result = await controller.GetByPlanAsync(planId, default);
        var summary = ((OkObjectResult)result.Result!).Value.Should().BeOfType<FrontierReplay.Summary>().Subject;

        var json  = JsonSerializer.Serialize(summary, CamelCase);
        var probe = JsonSerializer.Deserialize<JsonElement>(json);

        // Top-level keys consumed by FrontierTimelineSummaryView.
        foreach (var key in new[] {
            "totalRows", "parsedRows", "skippedRows", "winsByMutator",
            "averageFrontierSize", "averageDroppedCount", "averageWeighted", "timeline" })
        {
            probe.TryGetProperty(key, out _).Should().BeTrue($"FrontierTimelineSummaryView reads `{key}`");
        }

        // Per-entry keys consumed by FrontierTimelineEntryView.
        var first = probe.GetProperty("timeline").EnumerateArray().First();
        foreach (var key in new[] {
            "iterationNumber", "winner", "weighted",
            "frontierLabels", "droppedLabels", "humanDescription" })
        {
            first.TryGetProperty(key, out _).Should().BeTrue($"FrontierTimelineEntryView reads `{key}`");
        }

        await db.DisposeAsync();
    }
}
