using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16b — pins <see cref="CameraOrchestrator"/>.</summary>
public sealed class CameraOrchestratorTests
{
    private static (Dictionary<string, NarrativeEntity> entities, Dictionary<string, EntityState> states) Universe(
        params NarrativeEntity[] roster)
    {
        var entities = roster.ToDictionary(e => e.Id, e => e, StringComparer.Ordinal);
        var states   = roster.ToDictionary(e => e.Id, EntityState.From, StringComparer.Ordinal);
        return (entities, states);
    }

    [Fact]
    public void Empty_Universe_Yields_Null_Focus()
    {
        var focus = CameraOrchestrator.Resolve(
            new Dictionary<string, NarrativeEntity>(),
            new Dictionary<string, EntityState>(),
            explicitHumanFocusId: null);
        focus.Should().BeNull();
    }

    [Fact]
    public void Explicit_Human_Focus_Is_Honoured_And_Reason_Stamped()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1",   "Arjun", EntityType.Human,  InfluenceProfile.Create(0.5, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("storm","S",     EntityType.Nature, InfluenceProfile.Create(0.9, 0.9, 0.9, 0.9)));

        var focus = CameraOrchestrator.Resolve(entities, states, explicitHumanFocusId: "h1");
        focus.Should().NotBeNull();
        focus!.EntityId.Should().Be("h1");
        focus.Reason.Should().Be(CameraFocusReason.ExplicitHuman);
    }

    [Fact]
    public void Explicit_NonHuman_Focus_Is_Ignored_And_Falls_Back_To_Argmax()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1",   "Arjun", EntityType.Human,  InfluenceProfile.Create(0.3, 0.3, 0.3, 0.3)),
            NarrativeEntity.Create("storm","S",     EntityType.Nature, InfluenceProfile.Create(0.9, 0.9, 0.9, 0.9)));

        var focus = CameraOrchestrator.Resolve(entities, states, explicitHumanFocusId: "storm");
        focus.Should().NotBeNull();
        focus!.EntityId.Should().Be("storm");
        focus.Reason.Should().Be(CameraFocusReason.MaxInfluence);
    }

    [Fact]
    public void Argmax_Picks_Entity_With_Highest_InfluenceMagnitude()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1",   "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.4, 0.4, 0.4, 0.4)),
            NarrativeEntity.Create("storm","Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.9, 0.9, 0.9)),
            NarrativeEntity.Create("dog",  "Bhola",   EntityType.Animal, InfluenceProfile.Create(0.5, 0.5, 0.5, 0.5)));

        var focus = CameraOrchestrator.Resolve(entities, states, explicitHumanFocusId: null);
        focus!.EntityId.Should().Be("storm");
        focus.InfluenceMagnitude.Should().BeApproximately(0.9, 1e-9);
    }

    [Fact]
    public void Tie_Break_Prefers_Human_Then_Ordinal_Id()
    {
        // All three at exactly 0.5 → Human wins on type rank, ties on type fall to id Ordinal.
        var (entities, states) = Universe(
            NarrativeEntity.Create("z_storm","S",     EntityType.Nature, InfluenceProfile.Create(0.5, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("h1",     "Arjun", EntityType.Human,  InfluenceProfile.Create(0.5, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("a_dog",  "Bhola", EntityType.Animal, InfluenceProfile.Create(0.5, 0.5, 0.5, 0.5)));

        var focus = CameraOrchestrator.Resolve(entities, states, explicitHumanFocusId: null);
        focus!.EntityId.Should().Be("h1");
    }

    [Fact]
    public void Resolve_Throws_On_Null_Inputs()
    {
        Action a = () => CameraOrchestrator.Resolve(null!, new Dictionary<string, EntityState>(), null);
        Action b = () => CameraOrchestrator.Resolve(new Dictionary<string, NarrativeEntity>(), null!, null);
        a.Should().Throw<ArgumentNullException>();
        b.Should().Throw<ArgumentNullException>();
    }
}
