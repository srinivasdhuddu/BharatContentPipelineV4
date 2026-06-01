using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Script;

public sealed class ScriptSceneTests
{
    [Fact]
    public void ScriptScene_StoresAllFieldsByValue()
    {
        var beat = Beat.Establishing("s1_b0", "s1", 0, 60, "calm", "wide dawn");
        var scene = new ScriptScene(
            Id: "s1",
            NarrativePlanId: "p1",
            OrderInPlan: 0,
            Title: "Dawn",
            DurationSeconds: 60,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            CharacterIds: ImmutableArray<string>.Empty,
            Beats: ImmutableArray.Create(beat),
            NarrativeNodeId: "setup_dawn");

        scene.Beats.Should().ContainSingle();
        scene.Phase.Should().Be(NarrativePhase.Setup);
        scene.NarrativeNodeId.Should().Be("setup_dawn");
    }

    [Fact]
    public void ScriptScene_CanCarryMultipleBeats()
    {
        var b0 = Beat.Establishing("s1_b0", "s1", 0, 30, "calm", "wide dawn");
        var b1 = Beat.Dialogue("s1_b1", "s1", 1, 30, "calm", "narrator", "Begin.");
        var scene = new ScriptScene(
            "s1", "p1", 0, "Dawn", 60,
            NarrativePhase.Setup, "calm",
            ImmutableArray.Create("narrator"),
            ImmutableArray.Create(b0, b1),
            null);

        scene.Beats.Should().HaveCount(2);
        scene.Beats[0].OrderInScene.Should().Be(0);
        scene.Beats[1].OrderInScene.Should().Be(1);
    }
}
