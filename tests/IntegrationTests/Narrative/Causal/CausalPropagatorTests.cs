using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16 — pins <see cref="CausalPropagator"/> behaviour.</summary>
public sealed class CausalPropagatorTests
{
    private static (Dictionary<string, NarrativeEntity> entities, Dictionary<string, EntityState> states) Universe(
        params NarrativeEntity[] roster)
    {
        var entities = roster.ToDictionary(e => e.Id, e => e, StringComparer.Ordinal);
        var states   = roster.ToDictionary(e => e.Id, EntityState.From, StringComparer.Ordinal);
        return (entities, states);
    }

    [Fact]
    public void No_Sources_Yields_No_Edges_And_Unchanged_States()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1", "Arjun", EntityType.Human, InfluenceProfile.Neutral));
        var r = CausalPropagator.Propagate(entities, states, Array.Empty<string>(), new DefaultInteractionRuleRegistry());
        r.Edges.Should().BeEmpty();
        r.States["h1"].Should().Be(states["h1"]);
    }

    [Fact]
    public void Strong_Storm_Rattles_A_Human_In_One_Hop()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("storm", "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.8, 0.7, 0.6)),
            NarrativeEntity.Create("h1",    "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.6)));

        var r = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry());

        r.Edges.Should().Contain(e => e.SourceEntityId == "storm" && e.TargetEntityId == "h1" && e.RuleName == "nature-rattles-human");
        r.States["h1"].Stability.Should().BeLessThan(states["h1"].Stability);
        r.States["h1"].Reactivity.Should().BeGreaterThan(states["h1"].Reactivity);
    }

    [Fact]
    public void Source_Below_Threshold_Fires_No_Rule()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("breeze", "Breeze", EntityType.Nature, InfluenceProfile.Create(0.2, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("h1",     "Arjun",  EntityType.Human,  InfluenceProfile.Neutral));

        var r = CausalPropagator.Propagate(entities, states, new[] { "breeze" }, new DefaultInteractionRuleRegistry());

        r.Edges.Should().BeEmpty();
        r.States["h1"].Should().Be(states["h1"]);
    }

    [Fact]
    public void Stoic_Target_With_Zero_Reactivity_Absorbs_Nothing()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("storm", "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("h1",    "Stoic",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.0)));

        var r = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry());

        // Reactivity scales delta to zero -> state equals -> edge skipped.
        r.States["h1"].Should().Be(states["h1"]);
        r.Edges.Should().BeEmpty();
    }

    [Fact]
    public void Two_Hop_Chain_Storm_Animal_Human_Records_Both_Edges()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("storm",  "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("dog",    "Bhola",   EntityType.Animal, InfluenceProfile.Create(0.6, 0.4, 0.3, 0.8)),
            NarrativeEntity.Create("h1",     "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.7)));

        var r = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry(), maxDepth: 3);

        r.Edges.Should().Contain(e => e.SourceEntityId == "storm" && e.TargetEntityId == "dog" && e.Depth == 0);
        r.Edges.Should().Contain(e => e.SourceEntityId == "dog"   && e.TargetEntityId == "h1"  && e.Depth >= 1);
    }

    [Fact]
    public void MaxDepth_Zero_Stops_After_Initial_Sources()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("storm",  "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("dog",    "Bhola",   EntityType.Animal, InfluenceProfile.Create(0.6, 0.4, 0.3, 0.8)),
            NarrativeEntity.Create("h1",     "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.7)));

        var r = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry(), maxDepth: 0);

        // depth 0 still fires direct edges from sources, but no second-hop dog→human.
        r.Edges.Should().NotContain(e => e.SourceEntityId == "dog" && e.TargetEntityId == "h1");
    }

    [Fact]
    public void Negative_MaxDepth_Throws()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1", "Arjun", EntityType.Human, InfluenceProfile.Neutral));
        Action act = () => CausalPropagator.Propagate(entities, states, new[] { "h1" }, new DefaultInteractionRuleRegistry(), maxDepth: -1);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Unknown_Source_Id_Is_Silently_Skipped()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("h1", "Arjun", EntityType.Human, InfluenceProfile.Neutral));
        var r = CausalPropagator.Propagate(entities, states, new[] { "ghost" }, new DefaultInteractionRuleRegistry());
        r.Edges.Should().BeEmpty();
    }

    [Fact]
    public void Run_Is_Deterministic_Across_Repeats()
    {
        var (entities, states) = Universe(
            NarrativeEntity.Create("storm", "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.5, 0.5, 0.5)),
            NarrativeEntity.Create("h1",    "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.7)),
            NarrativeEntity.Create("h2",    "Bhima",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.7)));

        var r1 = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry());
        var r2 = CausalPropagator.Propagate(entities, states, new[] { "storm" }, new DefaultInteractionRuleRegistry());

        r1.Edges.Select(e => $"{e.SourceEntityId}|{e.RuleName}|{e.TargetEntityId}|{e.Depth}")
          .Should().BeEquivalentTo(
              r2.Edges.Select(e => $"{e.SourceEntityId}|{e.RuleName}|{e.TargetEntityId}|{e.Depth}"),
              opts => opts.WithStrictOrdering());
    }
}
