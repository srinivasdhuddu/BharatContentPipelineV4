using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Performance;

/// <summary>BNOS Commit 4 — tests for <see cref="PerformanceCompiler"/>.</summary>
public class PerformanceCompilerTests
{
    private static Beat B(string id, string emotion, BeatKind kind, int duration, string? character = "hero") =>
        new(
            Id: id,
            SceneId: "scene_1",
            OrderInScene: 0,
            Kind: kind,
            DurationSeconds: duration,
            Emotion: emotion,
            CharacterIds: character is null ? ImmutableArray<string>.Empty : ImmutableArray.Create(character),
            DialogueText: kind == BeatKind.Dialogue ? "hello" : null,
            ActionDescription: kind == BeatKind.Action ? "swings sword" : null,
            VisualDescription: null,
            NarrativeNodeId: null);

    private static StyleProfile MinimalProfile() =>
        new(
            Name: "Mini",
            Rules: new[]
            {
                new EmotionToShotRule("desperation", null, ShotType.CloseUp,    CameraMove.Handheld, 85,  2, 6, "tight on {character}; {emotion}"),
                new EmotionToShotRule("*",           BeatKind.Dialogue, ShotType.MediumShot, CameraMove.Static, 50,  2, 8, "ms on {character}; {kind}"),
                new EmotionToShotRule("*",           BeatKind.Action,   ShotType.WideShot,   CameraMove.Dolly,  35,  2, 8, "action; {emotion}"),
            },
            Fallback: new EmotionToShotRule("*", null, ShotType.MediumShot, CameraMove.Static, 50, 2, 6, "fb {character}"));

    [Fact]
    public void Compile_Empty_Beats_Returns_Empty()
    {
        var shots = PerformanceCompiler.Instance.Compile(System.Array.Empty<Beat>(), MinimalProfile());
        shots.Should().BeEmpty();
    }

    [Fact]
    public void Compile_Emits_One_Shot_Per_Beat_In_Order()
    {
        var beats = new[]
        {
            B("b0", "desperation", BeatKind.Visual,   3),
            B("b1", "calm",        BeatKind.Dialogue, 4),
            B("b2", "fury",        BeatKind.Action,   5),
        };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots.Should().HaveCount(3);
        shots[0].BeatId.Should().Be("b0");
        shots[1].BeatId.Should().Be("b1");
        shots[2].BeatId.Should().Be("b2");
    }

    [Fact]
    public void Compile_Picks_Specific_Emotion_Rule_Over_Wildcard()
    {
        var beats = new[] { B("b0", "desperation", BeatKind.Visual, 3) };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots[0].Type.Should().Be(ShotType.CloseUp);
        shots[0].CameraMove.Should().Be(CameraMove.Handheld);
        shots[0].LensMm.Should().Be(85);
    }

    [Fact]
    public void Compile_Falls_Back_When_No_Rule_Matches()
    {
        var beats = new[] { B("b0", "wonder", BeatKind.Establishing, 4, character: "hero") };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots[0].Type.Should().Be(ShotType.MediumShot);
        shots[0].LensMm.Should().Be(50);
        shots[0].Notes.Should().Contain("hero");
    }

    [Fact]
    public void Compile_Clamps_Duration_To_Rule_Bounds()
    {
        // Beat asks for 60s but rule maxes at 6 -> shot should be 6s.
        var hugeBeats = new[] { B("b0", "desperation", BeatKind.Visual, 60) };
        // Beat asks for 1s but rule mins at 2 -> shot should be 2s.
        var tinyBeats = new[] { B("b0", "desperation", BeatKind.Visual, 1) };

        var huge = PerformanceCompiler.Instance.Compile(hugeBeats, MinimalProfile())[0];
        var tiny = PerformanceCompiler.Instance.Compile(tinyBeats, MinimalProfile())[0];

        huge.DurationSeconds.Should().Be(6);
        tiny.DurationSeconds.Should().Be(2);
    }

    [Fact]
    public void Compile_Renders_Note_Tokens()
    {
        var beats = new[] { B("b0", "desperation", BeatKind.Visual, 3, character: "krishna") };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots[0].Notes.Should().Contain("krishna").And.Contain("desperation");
    }

    [Fact]
    public void Compile_Stamps_StyleProfileName_On_Every_Shot()
    {
        var beats = new[] { B("b0", "calm", BeatKind.Dialogue, 3) };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots[0].StyleProfileName.Should().Be("Mini");
    }

    [Fact]
    public void Compile_Generates_Stable_Shot_Ids()
    {
        var beats = new[] { B("scene_2_beat_4", "calm", BeatKind.Dialogue, 3) };

        var shots = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        shots[0].Id.Should().Be("scene_2_beat_4_shot_0");
        shots[0].OrderInBeat.Should().Be(0);
    }

    [Fact]
    public void Compile_Is_Deterministic()
    {
        var beats = new[]
        {
            B("b0", "desperation", BeatKind.Visual,   3),
            B("b1", "calm",        BeatKind.Dialogue, 4),
        };

        var a = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());
        var b = PerformanceCompiler.Instance.Compile(beats, MinimalProfile());

        b.Should().BeEquivalentTo(a);
    }

    [Fact]
    public void Compile_With_IndianEpicDrama_Profile_Picks_Crane_For_Establishing()
    {
        var profile = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.IndianEpicDrama);
        var beats = new[] { B("b0", "calm", BeatKind.Establishing, 6, character: null) };

        var shots = PerformanceCompiler.Instance.Compile(beats, profile);

        shots[0].Type.Should().Be(ShotType.Establishing);
        shots[0].CameraMove.Should().Be(CameraMove.Crane);
    }

    [Fact]
    public void Compile_With_Hollywood_Profile_Uses_OTS_For_Dialogue()
    {
        var profile = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.Hollywood);
        // Use an emotion with no specific Hollywood rule so the wildcard *Dialogue → OTS rule wins.
        var beats = new[] { B("b0", "happy", BeatKind.Dialogue, 4) };

        var shots = PerformanceCompiler.Instance.Compile(beats, profile);

        shots[0].Type.Should().Be(ShotType.OverTheShoulder);
    }

    [Fact]
    public void Compile_Same_Beats_Different_Profiles_Yield_Different_Shots()
    {
        var indian    = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.IndianEpicDrama);
        var hollywood = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.Hollywood);
        var beats = new[] { B("b0", "calm", BeatKind.Dialogue, 4) };

        var i = PerformanceCompiler.Instance.Compile(beats, indian)[0];
        var h = PerformanceCompiler.Instance.Compile(beats, hollywood)[0];

        // Both shouldn't be identical — Indian uses MS, Hollywood uses OTS.
        i.Type.Should().NotBe(h.Type);
        i.StyleProfileName.Should().Be("IndianEpicDrama");
        h.StyleProfileName.Should().Be("Hollywood");
    }

    [Fact]
    public void Compile_Throws_On_Null_Beats()
    {
        var act = () => PerformanceCompiler.Instance.Compile(null!, MinimalProfile());
        act.Should().Throw<System.ArgumentNullException>();
    }

    [Fact]
    public void Compile_Throws_On_Null_Profile()
    {
        var act = () => PerformanceCompiler.Instance.Compile(System.Array.Empty<Beat>(), null!);
        act.Should().Throw<System.ArgumentNullException>();
    }

    [Fact]
    public void Compile_Throws_On_Null_Beat_Entry()
    {
        var beats = new Beat[] { null! };
        var act = () => PerformanceCompiler.Instance.Compile(beats, MinimalProfile());
        act.Should().Throw<System.ArgumentException>();
    }
}
