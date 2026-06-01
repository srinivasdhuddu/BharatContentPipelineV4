using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Causal;
using SharedLibrary.Narrative.Graph;
using Xunit;

namespace IntegrationTests.Narrative.Causal;

/// <summary>BNOS Commit 16b — pins <see cref="WorldInfluenceSource"/>.</summary>
public sealed class WorldInfluenceSourceTests
{
    private static NarrativeNode NodeWithSources(string? csv) =>
        new(
            Id: "n1",
            Type: NodeType.Linear,
            Phase: NarrativePhase.Setup,
            DurationSeconds: 30,
            Emotion: "calm",
            Characters: Array.Empty<string>(),
            Payload: new NodePayload(
                Tags: csv is null
                    ? ImmutableDictionary<string, string>.Empty
                    : ImmutableDictionary<string, string>.Empty.Add(CausalTagKeys.EntitySources, csv)));

    [Fact]
    public void SourcesOf_Empty_Tag_Bag_Returns_Empty()
    {
        WorldInfluenceSource.SourcesOf(NodeWithSources(null)).Should().BeEmpty();
    }

    [Fact]
    public void SourcesOf_Whitespace_Csv_Returns_Empty()
    {
        WorldInfluenceSource.SourcesOf(NodeWithSources("   ")).Should().BeEmpty();
    }

    [Fact]
    public void SourcesOf_Trims_And_Dedupes_Ordinal_Sorted()
    {
        WorldInfluenceSource.SourcesOf(NodeWithSources(" storm , dog , storm , ant "))
            .Should().BeEquivalentTo(new[] { "ant", "dog", "storm" }, opts => opts.WithStrictOrdering());
    }

    [Fact]
    public void SourcesOf_Throws_On_Null_Node()
    {
        Action act = () => WorldInfluenceSource.SourcesOf(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AdvanceBeat_Without_Sources_Yields_No_Edges()
    {
        var entities = new Dictionary<string, NarrativeEntity>
        {
            ["h1"] = NarrativeEntity.Create("h1", "Arjun", EntityType.Human, InfluenceProfile.Neutral),
        };
        var states = entities.ToDictionary(kv => kv.Key, kv => EntityState.From(kv.Value));

        var r = WorldInfluenceSource.AdvanceBeat(entities, states, NodeWithSources(null), new DefaultInteractionRuleRegistry());
        r.Edges.Should().BeEmpty();
    }

    [Fact]
    public void AdvanceBeat_With_Storm_Source_Rattles_Human()
    {
        var entities = new Dictionary<string, NarrativeEntity>
        {
            ["storm"] = NarrativeEntity.Create("storm", "Cyclone", EntityType.Nature, InfluenceProfile.Create(0.9, 0.5, 0.5, 0.5)),
            ["h1"]    = NarrativeEntity.Create("h1",    "Arjun",   EntityType.Human,  InfluenceProfile.Create(0.5, 0.7, 0.5, 0.6)),
        };
        var states = entities.ToDictionary(kv => kv.Key, kv => EntityState.From(kv.Value));

        var r = WorldInfluenceSource.AdvanceBeat(entities, states, NodeWithSources("storm"), new DefaultInteractionRuleRegistry());
        r.Edges.Should().Contain(e => e.SourceEntityId == "storm" && e.TargetEntityId == "h1" && e.RuleName == "nature-rattles-human");
    }
}
