using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Perception;
using Xunit;

namespace IntegrationTests.Narrative.Perception;

/// <summary>BNOS Phase I §2 — pins per-character meaning projection.</summary>
public sealed class MeaningMapTests
{
    private static NarrativeNode N(int id, NarrativePhase phase, string emotion, params string[] chars) =>
        new($"n_{id}", NodeType.Linear, phase, 60, emotion,
            chars.Length == 0 ? new[] { "h1" } : chars,
            NodePayload.Empty);

    [Fact]
    public void Empty_Graph_Has_Empty_Map_And_Zero_Mean()
    {
        var map = MeaningMap.Build(System.Array.Empty<NarrativeNode>());
        map.Should().BeEmpty();
        MeaningMap.Mean(map).Should().Be(0d);
    }

    [Fact]
    public void Single_Node_Yields_Zero_Meaning_For_Its_Character()
    {
        var nodes = new[] { N(0, NarrativePhase.Hook, "fear", "hero") };
        var map = MeaningMap.Build(nodes);
        map.Should().ContainKey("hero");
        map["hero"].Should().Be(0d);
    }

    [Fact]
    public void Emotion_Label_Shift_Adds_LabelShiftWeight()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Hook, "fear",        "hero"),
            N(1, NarrativePhase.Conflict, "anger",   "hero"),
        };
        var map = MeaningMap.Build(nodes);
        // Both shift label AND charge stays charged → +LabelShift only
        map["hero"].Should().BeApproximately(MeaningMap.LabelShiftWeight, 1e-9);
    }

    [Fact]
    public void Calm_To_Charged_Crossing_Adds_Both_Weights()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Setup,    "calm",  "hero"),
            N(1, NarrativePhase.Conflict, "anger", "hero"),
        };
        var map = MeaningMap.Build(nodes);
        map["hero"].Should().BeApproximately(
            MeaningMap.LabelShiftWeight + MeaningMap.ChargeShiftWeight, 1e-9);
    }

    [Fact]
    public void Multiple_Characters_Tracked_Independently()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Setup, "calm",   "hero"),
            N(1, NarrativePhase.Hook,  "fear",   "hero", "ally"),
            N(2, NarrativePhase.Hook,  "fear",   "ally"),  // ally enters charged baseline immediately
        };
        var map = MeaningMap.Build(nodes);
        map.Should().ContainKey("hero");
        map.Should().ContainKey("ally");

        // hero: calm → fear (label + charge crossing) = 1.0; then no more nodes for hero.
        map["hero"].Should().BeApproximately(
            MeaningMap.LabelShiftWeight + MeaningMap.ChargeShiftWeight, 1e-9);

        // ally: first sighting "fear" → 0; second sighting "fear" → 0.
        map["ally"].Should().Be(0d);
    }
}
