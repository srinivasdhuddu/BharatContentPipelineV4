using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Seeds;
using Xunit;

namespace IntegrationTests.IntelligenceService;

public sealed class NarrativePlanRepositoryTests
{
    private static (IntelDbContext db, NarrativePlanRepository repo) NewRepo()
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new IntelDbContext(options);
        return (db, new NarrativePlanRepository(db));
    }

    private static NarrativePlan BuildSimplePlan(string id = "11111111-1111-1111-1111-111111111111")
    {
        var graph = FishermanStormSeed.Build();
        var factory = new DeterministicBeatFactory();

        var sceneIntel = new SceneIntel(
            Id: "scene1",
            Title: "Dawn",
            DurationSeconds: 60,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            Characters: ImmutableArray.Create("fisherman"),
            RawScriptText: "A wide dawn breaks. The fisherman walks to the boat.",
            NarrativeNodeId: "setup_dawn");

        var beats = factory.FromScene(sceneIntel);
        var scene = new ScriptScene(
            Id: "scene1",
            NarrativePlanId: id,
            OrderInPlan: 0,
            Title: "Dawn",
            DurationSeconds: 60,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            CharacterIds: ImmutableArray.Create("fisherman"),
            Beats: beats,
            NarrativeNodeId: "setup_dawn");

        return NarrativePlan.Create(id, "Test", "A fisherman lost at sea.", ImmutableArray.Create(scene), graph);
    }

    [Fact]
    public async Task UpsertAsync_PersistsRoot_Scenes_Beats_Nodes_Edges()
    {
        var (db, repo) = NewRepo();
        await using var _ = db;

        var plan = BuildSimplePlan();
        var entity = await repo.UpsertAsync(plan);

        entity.Title.Should().Be("Test");
        entity.ContentHash.Should().NotBeEmpty();

        (await db.NarrativeNodes.CountAsync()).Should().Be(plan.Graph.Nodes.Count);
        (await db.NarrativeEdges.CountAsync()).Should().Be(plan.Graph.Edges.Count);
        (await db.ScriptScenes.CountAsync()).Should().Be(plan.Scenes.Count);
        (await db.Beats.CountAsync()).Should().Be(plan.Scenes.Sum(s => s.Beats.Count));
    }

    [Fact]
    public async Task UpsertAsync_WritesAuditTrailRow()
    {
        var (db, repo) = NewRepo();
        await using var _ = db;

        await repo.UpsertAsync(BuildSimplePlan());

        var audit = await db.AuditTrailEntries.SingleAsync();
        audit.Operation.Should().Be("narrative-plan.upsert");
        audit.AggregateId.Should().NotBeNull();
        audit.PayloadJson.Should().Contain("contentHash");
    }

    [Fact]
    public async Task UpsertAsync_IsIdempotent_AndProducesSameContentHash()
    {
        var (db, repo) = NewRepo();
        await using var _ = db;

        var first = await repo.UpsertAsync(BuildSimplePlan());
        var second = await repo.UpsertAsync(BuildSimplePlan());

        first.Id.Should().Be(second.Id);
        first.ContentHash.Should().Be(second.ContentHash,
            because: "the canonical projection is deterministic");

        // Children replaced wholesale — counts must not double up.
        (await db.ScriptScenes.CountAsync()).Should().Be(1);
        (await db.NarrativeNodes.CountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task GetScenesAsync_ReturnsScenes_OrderedByOrderInPlan()
    {
        var (db, repo) = NewRepo();
        await using var _ = db;

        var plan = BuildSimplePlan();
        var entity = await repo.UpsertAsync(plan);

        var scenes = await repo.GetScenesAsync(entity.Id);
        scenes.Should().ContainSingle();
        scenes[0].OrderInPlan.Should().Be(0);
        scenes[0].SceneKey.Should().Be("scene1");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenMissing()
    {
        var (db, repo) = NewRepo();
        await using var _ = db;

        (await repo.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
    }
}
