using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using IntelligenceService.Services;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.Seeds;
using Xunit;

namespace IntegrationTests.IntelligenceService;

public sealed class IntelDbContextTests
{
    private static IntelDbContext NewInMemoryContext(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .Options;
        return new IntelDbContext(options);
    }

    [Fact]
    public async Task DbSets_AreAvailable_AndPersistRoundTripBasic()
    {
        await using var db = NewInMemoryContext();

        var plan = new NarrativePlanEntity
        {
            Id = Guid.NewGuid(),
            Title = "Hello",
            OneLineSentence = "A test plan.",
            TotalDurationSeconds = 60,
            ContentHash = "ABC123",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        db.NarrativePlans.Add(plan);
        await db.SaveChangesAsync();

        var fetched = await db.NarrativePlans.FirstAsync(p => p.Id == plan.Id);
        fetched.Title.Should().Be("Hello");
    }

    [Fact]
    public async Task AllNineEntitySets_AreExposedAndQueryable()
    {
        await using var db = NewInMemoryContext();
        // The smoke test: every DbSet must be reachable without throwing.
        (await db.NarrativePlans.CountAsync()).Should().Be(0);
        (await db.NarrativeNodes.CountAsync()).Should().Be(0);
        (await db.NarrativeEdges.CountAsync()).Should().Be(0);
        (await db.ScriptScenes.CountAsync()).Should().Be(0);
        (await db.Beats.CountAsync()).Should().Be(0);
        (await db.CharacterIdentities.CountAsync()).Should().Be(0);
        (await db.ScriptCharacters.CountAsync()).Should().Be(0);
        (await db.NarrativeMutations.CountAsync()).Should().Be(0);
        (await db.AuditTrailEntries.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ChildEntitiesPersist_WithCorrectPlanLinkage()
    {
        await using var db = NewInMemoryContext();

        var planId = Guid.NewGuid();
        var sceneId = Guid.NewGuid();
        db.NarrativePlans.Add(new NarrativePlanEntity { Id = planId, Title = "p", OneLineSentence = "s", TotalDurationSeconds = 60, ContentHash = "x" });
        db.ScriptScenes.Add(new ScriptSceneEntity
        {
            Id = sceneId, NarrativePlanId = planId, SceneKey = "scene1",
            OrderInPlan = 0, Title = "Dawn", DurationSeconds = 60,
            Phase = (int)NarrativePhase.Setup, Emotion = "calm",
            CharactersCsv = "fisherman",
        });
        db.Beats.Add(new BeatEntity
        {
            Id = Guid.NewGuid(), NarrativePlanId = planId, ScriptSceneId = sceneId,
            BeatKey = "scene1_b0", OrderInScene = 0, Kind = (int)BeatKind.Establishing,
            DurationSeconds = 60, Emotion = "calm", CharactersCsv = "",
            VisualDescription = "wide dawn",
        });
        await db.SaveChangesAsync();

        var beats = await db.Beats.Where(b => b.NarrativePlanId == planId).ToListAsync();
        beats.Should().ContainSingle();
        beats[0].VisualDescription.Should().Be("wide dawn");
    }
}
