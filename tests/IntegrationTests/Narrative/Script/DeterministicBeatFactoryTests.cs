using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Script;

public sealed class DeterministicBeatFactoryTests
{
    private readonly DeterministicBeatFactory _factory = new();

    private static SceneIntel Scene(string raw, int duration = 60, params string[] characters) =>
        new(
            Id: "scene1",
            Title: "Test Scene",
            DurationSeconds: duration,
            Phase: NarrativePhase.Setup,
            Emotion: "calm",
            Characters: characters.ToImmutableArray(),
            RawScriptText: raw,
            NarrativeNodeId: "n1");

    [Fact]
    public void EmptyScriptText_ProducesSingleEstablishingBeat()
    {
        var beats = _factory.FromScene(Scene(string.Empty));
        beats.Should().ContainSingle();
        beats[0].Kind.Should().Be(BeatKind.Establishing);
        beats[0].DurationSeconds.Should().Be(60);
    }

    [Fact]
    public void DurationsSumToSceneDuration_Exactly()
    {
        var raw = "A wide dawn breaks. The fisherman steps onto the boat. Waves crack against the hull.";
        var beats = _factory.FromScene(Scene(raw, duration: 90, "fisherman"));
        beats.Sum(b => b.DurationSeconds).Should().Be(90);
    }

    [Fact]
    public void QuotedSentence_ClassifiedAsDialogue_AndExtractsText()
    {
        var raw = "\"Hold on, brother!\"";
        var beats = _factory.FromScene(Scene(raw, duration: 12, "fisherman"));

        beats.Should().ContainSingle();
        beats[0].Kind.Should().Be(BeatKind.Dialogue);
        beats[0].DialogueText.Should().Be("Hold on, brother!");
        beats[0].CharacterIds.Should().ContainSingle().Which.Should().Be("fisherman");
    }

    [Fact]
    public void StageDirection_BracketedSentence_ClassifiedAsAction()
    {
        var raw = "[He grips the wheel tight.]";
        var beats = _factory.FromScene(Scene(raw, duration: 10, "fisherman"));

        beats.Should().ContainSingle();
        beats[0].Kind.Should().Be(BeatKind.Action);
        beats[0].ActionDescription.Should().Be("He grips the wheel tight.");
    }

    [Fact]
    public void TransitionKeyword_ProducesTransitionBeat()
    {
        var raw = "Cut to the storm at midnight.";
        var beats = _factory.FromScene(Scene(raw, duration: 5));
        beats[0].Kind.Should().Be(BeatKind.Transition);
    }

    [Fact]
    public void FirstSentenceWithCharacters_StillProducesEstablishing_OncePerScene()
    {
        var raw = "A wide dawn breaks over the village. The fisherman walks to the boat. Waves crash.";
        var beats = _factory.FromScene(Scene(raw, duration: 90, "fisherman"));

        beats.Count(b => b.Kind == BeatKind.Establishing).Should().Be(1,
            because: "exactly one establishing beat is emitted per scene");
        beats.Skip(1).Should().AllSatisfy(b =>
            b.Kind.Should().NotBe(BeatKind.Establishing));
    }

    [Fact]
    public void FromScene_IsDeterministic()
    {
        var raw = "A wide dawn. \"Begin.\" [He steps forward.] Cut to dusk.";
        var s = Scene(raw, duration: 40, "narrator");

        var first = _factory.FromScene(s);
        var second = _factory.FromScene(s);

        first.Should().BeEquivalentTo(second, o => o.WithStrictOrdering());
    }

    [Fact]
    public void OrderInScene_IsContiguousFromZero()
    {
        var raw = "First. Second. Third. Fourth.";
        var beats = _factory.FromScene(Scene(raw, duration: 40, "narrator"));
        beats.Select(b => b.OrderInScene).Should().BeEquivalentTo(new[] { 0, 1, 2, 3 },
            o => o.WithStrictOrdering());
    }

    [Fact]
    public void EveryBeat_CarriesSceneId_AndUniqueBeatId()
    {
        var raw = "First. Second. Third.";
        var beats = _factory.FromScene(Scene(raw, duration: 30, "narrator"));
        beats.Should().AllSatisfy(b => b.SceneId.Should().Be("scene1"));
        beats.Select(b => b.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void PathologicalShortDuration_CoalescesIntoSingleBeat()
    {
        // 5 sentences but only 2 seconds — must not produce zero-duration beats.
        var raw = "A. B. C. D. E.";
        var beats = _factory.FromScene(Scene(raw, duration: 2, "narrator"));
        beats.Should().AllSatisfy(b => b.DurationSeconds.Should().BeGreaterThan(0));
        beats.Sum(b => b.DurationSeconds).Should().Be(2);
    }
}
