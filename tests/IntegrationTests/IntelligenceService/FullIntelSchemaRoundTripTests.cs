using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using IntelligenceService.Data;
using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IntegrationTests.IntelligenceService;

/// <summary>BNOS Commit 7b — round-trip tests for the 8 new entities + the extended CharacterIdentity columns.</summary>
public sealed class FullIntelSchemaRoundTripTests
{
    private static IntelDbContext NewDb() =>
        new(new DbContextOptionsBuilder<IntelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task Shot_RoundTrips()
    {
        await using var db = NewDb();
        var planId = Guid.NewGuid();
        var beatId = Guid.NewGuid();
        db.Shots.Add(new ShotEntity
        {
            Id = Guid.NewGuid(),
            NarrativePlanId = planId,
            BeatId = beatId,
            ShotKey = "scene_0_beat_0_shot_0",
            OrderInBeat = 0,
            Type = 2,
            DurationSeconds = 4,
            CameraMove = 1,
            LensMm = 50,
            Notes = "ms on hero; calm",
            StyleProfileName = "Hollywood",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.Shots.SingleAsync();
        loaded.ShotKey.Should().Be("scene_0_beat_0_shot_0");
        loaded.StyleProfileName.Should().Be("Hollywood");
        loaded.LensMm.Should().Be(50);
    }

    [Fact]
    public async Task ConversationGraph_RoundTrips_With_Json_Defaults()
    {
        await using var db = NewDb();
        db.ConversationGraphs.Add(new ConversationGraphEntity
        {
            Id = Guid.NewGuid(),
            NarrativePlanId = Guid.NewGuid(),
            BeatId = Guid.NewGuid(),
            GraphKey = "scene_1_beat_3_convo",
            TurnsJson = "[{\"id\":\"t0\"}]",
            EdgesJson = "[]",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.ConversationGraphs.SingleAsync();
        loaded.GraphKey.Should().Be("scene_1_beat_3_convo");
        loaded.TurnsJson.Should().Contain("t0");
        loaded.EdgesJson.Should().Be("[]");
    }

    [Fact]
    public async Task AssetPriorityNode_RoundTrips()
    {
        await using var db = NewDb();
        db.AssetPriorityNodes.Add(new AssetPriorityNodeEntity
        {
            Id = Guid.NewGuid(),
            NarrativePlanId = Guid.NewGuid(),
            AssetKey = "char:hero/face",
            PriorityScore = 0.92,
            Tier = 0,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.AssetPriorityNodes.SingleAsync();
        loaded.PriorityScore.Should().BeApproximately(0.92, 1e-9);
        loaded.Tier.Should().Be(0);
    }

    [Fact]
    public async Task AssetReadinessSchedule_RoundTrips()
    {
        await using var db = NewDb();
        db.AssetReadinessSchedules.Add(new AssetReadinessScheduleEntity
        {
            Id = Guid.NewGuid(),
            NarrativePlanId = Guid.NewGuid(),
            AssetKey = "bgm:storm",
            ReadyAtSeconds = 12,
            IsReady = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.AssetReadinessSchedules.SingleAsync();
        loaded.ReadyAtSeconds.Should().Be(12);
        loaded.IsReady.Should().BeFalse();
    }

    [Fact]
    public async Task LabFeedbackEvent_RoundTrips()
    {
        await using var db = NewDb();
        db.LabFeedbackEvents.Add(new LabFeedbackEventEntity
        {
            Id = Guid.NewGuid(),
            JobId = Guid.NewGuid(),
            ScorerName = "syncnet",
            Score = 0.88,
            ThresholdMet = true,
            PayloadJson = "{\"frames\":120}",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.LabFeedbackEvents.SingleAsync();
        loaded.ScorerName.Should().Be("syncnet");
        loaded.ThresholdMet.Should().BeTrue();
        loaded.PayloadJson.Should().Contain("frames");
    }

    [Fact]
    public async Task DecisionTrainingExample_RoundTrips()
    {
        await using var db = NewDb();
        db.DecisionTrainingExamples.Add(new DecisionTrainingExampleEntity
        {
            Id = Guid.NewGuid(),
            FeatureJson = "{\"emotion\":\"calm\"}",
            LabelJson = "{\"shot\":\"medium\"}",
            Source = "human",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.DecisionTrainingExamples.SingleAsync();
        loaded.Source.Should().Be("human");
    }

    [Fact]
    public async Task DecisionPrediction_RoundTrips()
    {
        await using var db = NewDb();
        db.DecisionPredictions.Add(new DecisionPredictionEntity
        {
            Id = Guid.NewGuid(),
            FeatureHash = "sha256:abc",
            Prediction = "shot=close-up",
            ConfidencePct = 87.5,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.DecisionPredictions.SingleAsync();
        loaded.FeatureHash.Should().Be("sha256:abc");
        loaded.ConfidencePct.Should().BeApproximately(87.5, 1e-9);
    }

    [Fact]
    public async Task SceneRenderPlan_RoundTrips()
    {
        await using var db = NewDb();
        db.SceneRenderPlans.Add(new SceneRenderPlanEntity
        {
            Id = Guid.NewGuid(),
            NarrativePlanId = Guid.NewGuid(),
            SceneKey = "scene_0",
            RenderEngine = "blender",
            BlueprintJson = "{\"frames\":24}",
            PriorityTier = 0,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.SceneRenderPlans.SingleAsync();
        loaded.RenderEngine.Should().Be("blender");
        loaded.PriorityTier.Should().Be(0);
    }

    [Fact]
    public async Task CharacterIdentity_New_Axes_RoundTrip()
    {
        await using var db = NewDb();
        db.CharacterIdentities.Add(new CharacterIdentityEntity
        {
            Id = Guid.NewGuid(),
            CharacterKey = "krishna",
            DisplayName = "Krishna",
            StyleHash = "sha:abc",
            VoicePresetId = "sarvam:meera",
            AppearanceJson = "{\"complexion\":\"deep blue\"}",
            BehaviourTagsJson = "[\"playful\",\"divine\"]",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.CharacterIdentities.SingleAsync();
        loaded.VoicePresetId.Should().Be("sarvam:meera");
        loaded.AppearanceJson.Should().Contain("complexion");
        loaded.BehaviourTagsJson.Should().Contain("playful");
    }

    [Fact]
    public async Task CharacterIdentity_New_Axes_Are_Optional()
    {
        await using var db = NewDb();
        db.CharacterIdentities.Add(new CharacterIdentityEntity
        {
            Id = Guid.NewGuid(),
            CharacterKey = "fisherman",
            DisplayName = "Fisherman",
            StyleHash = "sha:def",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var loaded = await db.CharacterIdentities.SingleAsync();
        loaded.VoicePresetId.Should().BeNull();
        loaded.AppearanceJson.Should().BeNull();
        loaded.BehaviourTagsJson.Should().BeNull();
    }

    [Fact]
    public async Task All_Eight_New_DbSets_Are_Wired()
    {
        await using var db = NewDb();
        // Touch each DbSet to prove it resolved.
        (await db.Shots.CountAsync()).Should().Be(0);
        (await db.ConversationGraphs.CountAsync()).Should().Be(0);
        (await db.AssetPriorityNodes.CountAsync()).Should().Be(0);
        (await db.AssetReadinessSchedules.CountAsync()).Should().Be(0);
        (await db.LabFeedbackEvents.CountAsync()).Should().Be(0);
        (await db.DecisionTrainingExamples.CountAsync()).Should().Be(0);
        (await db.DecisionPredictions.CountAsync()).Should().Be(0);
        (await db.SceneRenderPlans.CountAsync()).Should().Be(0);
    }
}
