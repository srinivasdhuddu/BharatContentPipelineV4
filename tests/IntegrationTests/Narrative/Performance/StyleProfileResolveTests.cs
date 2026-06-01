using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Performance;

/// <summary>BNOS Commit 4 — tests for <see cref="StyleProfile.Resolve"/>.</summary>
public class StyleProfileResolveTests
{
    private static Beat B(string emotion, BeatKind kind, int duration = 4, string? character = "hero") =>
        new(
            Id: "b",
            SceneId: "s",
            OrderInScene: 0,
            Kind: kind,
            DurationSeconds: duration,
            Emotion: emotion,
            CharacterIds: character is null ? ImmutableArray<string>.Empty : ImmutableArray.Create(character),
            DialogueText: kind == BeatKind.Dialogue ? "..." : null,
            ActionDescription: kind == BeatKind.Action ? "..." : null,
            VisualDescription: null,
            NarrativeNodeId: null);

    private static EmotionToShotRule Rule(string emotion, BeatKind? kind, ShotType type) =>
        new(emotion, kind, type, CameraMove.Static, LensMm: 50,
            MinDurationSeconds: 1, MaxDurationSeconds: 10, NotesTemplate: "x");

    [Fact]
    public void Resolve_Picks_First_Matching_Rule()
    {
        var profile = new StyleProfile(
            Name: "T",
            Rules: new[]
            {
                Rule("desperation", null, ShotType.CloseUp),
                Rule("desperation", null, ShotType.WideShot), // never reached
            },
            Fallback: Rule("*", null, ShotType.MediumShot));

        var rule = profile.Resolve(B("desperation", BeatKind.Visual));

        rule.ShotType.Should().Be(ShotType.CloseUp);
    }

    [Fact]
    public void Resolve_Wildcard_Matches_Any_Emotion()
    {
        var profile = new StyleProfile(
            Name: "T",
            Rules: new[] { Rule("*", BeatKind.Dialogue, ShotType.OverTheShoulder) },
            Fallback: Rule("*", null, ShotType.MediumShot));

        profile.Resolve(B("happy",        BeatKind.Dialogue)).ShotType.Should().Be(ShotType.OverTheShoulder);
        profile.Resolve(B("desperation",  BeatKind.Dialogue)).ShotType.Should().Be(ShotType.OverTheShoulder);
    }

    [Fact]
    public void Resolve_BeatKind_Filter_Is_Honoured()
    {
        var profile = new StyleProfile(
            Name: "T",
            Rules: new[]
            {
                Rule("calm", BeatKind.Dialogue, ShotType.MediumShot),
                // No rule for calm + Visual ⇒ falls through.
            },
            Fallback: Rule("*", null, ShotType.WideShot));

        profile.Resolve(B("calm", BeatKind.Dialogue)).ShotType.Should().Be(ShotType.MediumShot);
        profile.Resolve(B("calm", BeatKind.Visual)).ShotType.Should().Be(ShotType.WideShot);
    }

    [Fact]
    public void Resolve_Falls_Back_When_Nothing_Matches()
    {
        var profile = new StyleProfile(
            Name: "T",
            Rules: new[] { Rule("fear", BeatKind.Dialogue, ShotType.CloseUp) },
            Fallback: Rule("*", null, ShotType.MediumShot));

        profile.Resolve(B("calm", BeatKind.Visual)).ShotType.Should().Be(ShotType.MediumShot);
    }

    [Fact]
    public void Resolve_Is_Case_Insensitive_On_Emotion()
    {
        var profile = new StyleProfile(
            Name: "T",
            Rules: new[] { Rule("Desperation", null, ShotType.CloseUp) },
            Fallback: Rule("*", null, ShotType.MediumShot));

        profile.Resolve(B("desperation", BeatKind.Visual)).ShotType.Should().Be(ShotType.CloseUp);
        profile.Resolve(B("DESPERATION", BeatKind.Visual)).ShotType.Should().Be(ShotType.CloseUp);
    }

    [Fact]
    public void Resolve_Throws_On_Null_Beat()
    {
        var profile = new StyleProfile("T", System.Array.Empty<EmotionToShotRule>(), Rule("*", null, ShotType.MediumShot));
        var act = () => profile.Resolve(null!);
        act.Should().Throw<System.ArgumentNullException>();
    }
}
