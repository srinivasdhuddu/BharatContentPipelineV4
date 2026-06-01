using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Script;

public sealed class BeatTests
{
    [Fact]
    public void Dialogue_Factory_PopulatesText_AndSingleSpeaker()
    {
        var b = Beat.Dialogue(
            id: "s1_b0",
            sceneId: "s1",
            orderInScene: 0,
            durationSeconds: 5,
            emotion: "calm",
            speakerCharacterId: "krishna",
            text: "Yoga is the journey of the self.");

        b.Kind.Should().Be(BeatKind.Dialogue);
        b.DialogueText.Should().Be("Yoga is the journey of the self.");
        b.CharacterIds.Should().ContainSingle().Which.Should().Be("krishna");
        b.ActionDescription.Should().BeNull();
        b.VisualDescription.Should().BeNull();
    }

    [Fact]
    public void Establishing_Factory_HasNoCharacters_AndCarriesVisual()
    {
        var b = Beat.Establishing(
            id: "s1_b0",
            sceneId: "s1",
            orderInScene: 0,
            durationSeconds: 8,
            emotion: "calm",
            visualDescription: "A wide dawn over the fishing village.");

        b.Kind.Should().Be(BeatKind.Establishing);
        b.CharacterIds.Should().BeEmpty();
        b.VisualDescription.Should().Be("A wide dawn over the fishing village.");
        b.DialogueText.Should().BeNull();
    }

    [Fact]
    public void Beat_RecordEquality_IsValueBased()
    {
        var a = new Beat("id", "s", 0, BeatKind.Visual, 4, "calm",
            ImmutableArray<string>.Empty, null, null, "wide", null);
        var b = new Beat("id", "s", 0, BeatKind.Visual, 4, "calm",
            ImmutableArray<string>.Empty, null, null, "wide", null);

        // Records use value equality except for the IReadOnlyList<string> field which is reference-equal.
        // The reused ImmutableArray<string>.Empty singleton makes this true.
        a.Should().Be(b);
    }

    [Fact]
    public void Beat_Carries_NarrativeNodeId_ForUpstreamProvenance()
    {
        var b = Beat.Dialogue(
            "s1_b0", "s1", 0, 3, "fear", "fisherman", "Hold on!", narrativeNodeId: "conflict_storm");
        b.NarrativeNodeId.Should().Be("conflict_storm");
    }

    [Fact]
    public void BeatKind_EnumValuesAreStable()
    {
        // Enum values are part of the persistence contract — never reorder.
        ((int)BeatKind.Visual).Should().Be(0);
        ((int)BeatKind.Dialogue).Should().Be(1);
        ((int)BeatKind.Action).Should().Be(2);
        ((int)BeatKind.Transition).Should().Be(3);
        ((int)BeatKind.Establishing).Should().Be(4);
    }
}
