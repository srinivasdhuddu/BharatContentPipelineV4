using FluentAssertions;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Performance;

/// <summary>BNOS Commit 4 — tests for <see cref="StyleProfileLoader"/>.</summary>
public class StyleProfileLoaderTests
{
    [Fact]
    public void LoadEmbedded_IndianEpicDrama_Returns_Profile_With_Rules_And_Fallback()
    {
        var profile = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.IndianEpicDrama);

        profile.Should().NotBeNull();
        profile.Name.Should().Be("IndianEpicDrama");
        profile.Rules.Should().NotBeEmpty();
        profile.Fallback.Should().NotBeNull();
    }

    [Fact]
    public void LoadEmbedded_Hollywood_Returns_Profile_With_Rules_And_Fallback()
    {
        var profile = StyleProfileLoader.LoadEmbedded(StyleProfileLoader.Hollywood);

        profile.Name.Should().Be("Hollywood");
        profile.Rules.Should().NotBeEmpty();
        profile.Fallback.Should().NotBeNull();
    }

    [Fact]
    public void LoadEmbedded_UnknownProfile_Throws_FileNotFoundException()
    {
        var act = () => StyleProfileLoader.LoadEmbedded("DoesNotExist");
        act.Should().Throw<System.IO.FileNotFoundException>();
    }

    [Fact]
    public void LoadFromJson_Parses_Wildcard_Emotion()
    {
        const string json = """
        {
          "name": "Test",
          "rules": [
            { "emotion": "*", "beatKind": "Dialogue", "shotType": "MediumShot", "cameraMove": "Static",
              "lensMm": 50, "minDurationSeconds": 2, "maxDurationSeconds": 5, "notesTemplate": "x" }
          ],
          "fallback": {
            "emotion": "*", "beatKind": null, "shotType": "WideShot", "cameraMove": "Static",
            "lensMm": 35, "minDurationSeconds": 2, "maxDurationSeconds": 5, "notesTemplate": "fb"
          }
        }
        """;

        var profile = StyleProfileLoader.LoadFromJson(json);

        profile.Rules.Should().HaveCount(1);
        profile.Rules[0].Emotion.Should().Be("*");
        profile.Rules[0].BeatKind.Should().Be(BeatKind.Dialogue);
        profile.Fallback.ShotType.Should().Be(ShotType.WideShot);
    }

    [Fact]
    public void LoadFromJson_Rejects_Missing_Fallback()
    {
        const string json = """{ "name": "x", "rules": [] }""";
        var act = () => StyleProfileLoader.LoadFromJson(json);
        act.Should().Throw<System.ArgumentException>();
    }

    [Fact]
    public void LoadFromJson_Rejects_Empty_Name()
    {
        const string json = """
        { "name": "", "rules": [], "fallback": {
            "emotion": "*", "shotType": "MediumShot", "cameraMove": "Static",
            "lensMm": 50, "minDurationSeconds": 2, "maxDurationSeconds": 5 } }
        """;
        var act = () => StyleProfileLoader.LoadFromJson(json);
        act.Should().Throw<System.ArgumentException>();
    }

    [Fact]
    public void LoadFromJson_Rejects_Inverted_Duration_Clamp()
    {
        const string json = """
        { "name": "x", "rules": [], "fallback": {
            "emotion": "*", "shotType": "MediumShot", "cameraMove": "Static",
            "lensMm": 50, "minDurationSeconds": 10, "maxDurationSeconds": 2 } }
        """;
        var act = () => StyleProfileLoader.LoadFromJson(json);
        act.Should().Throw<System.ArgumentException>();
    }

    [Fact]
    public void LoadFromJson_Rejects_Zero_LensMm()
    {
        const string json = """
        { "name": "x", "rules": [], "fallback": {
            "emotion": "*", "shotType": "MediumShot", "cameraMove": "Static",
            "lensMm": 0, "minDurationSeconds": 2, "maxDurationSeconds": 5 } }
        """;
        var act = () => StyleProfileLoader.LoadFromJson(json);
        act.Should().Throw<System.ArgumentException>();
    }
}
