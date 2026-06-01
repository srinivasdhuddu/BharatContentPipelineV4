// Cinema OS Phase X · M.1b.2 (KAN-21) — FirstMovie speaker preset tests.

using FluentAssertions;
using VoiceService.Services;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class FirstMovieSpeakerPresetsTests
{
    [Fact]
    public void Registry_Exposes_Exactly_Three_Presets_Krishna_Arjuna_Narrator()
    {
        var keys = FirstMovieSpeakerPresets.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        keys.Should().Equal(new[] { "arjuna", "krishna", "narrator" });
        FirstMovieSpeakerPresets.All.Should().HaveCount(3);
    }

    [Theory]
    [InlineData("krishna",  "krishna-male-warm")]
    [InlineData("arjuna",   "arjuna-male-young")]
    [InlineData("narrator", "narrator-female-epic")]
    public void Get_MapsSpeakerKey_To_LockedIndicTtsVoiceId(string key, string voiceId)
    {
        var p = FirstMovieSpeakerPresets.Get(key);
        p.ProviderId.Should().Be("indic-tts");
        p.VoiceId.Should().Be(voiceId);
        p.Language.Should().Be("en-IN");
        p.SpeakerKey.Should().Be(key);
    }

    [Theory]
    [InlineData("Krishna")]
    [InlineData("KRISHNA")]
    [InlineData("  arjuna  ")]
    public void Lookup_IsCaseInsensitive_AndTrims(string input)
    {
        FirstMovieSpeakerPresets.TryGet(input, out var p).Should().BeTrue();
        p.Should().NotBeNull();
    }

    [Theory]
    [InlineData("rama")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGet_ReturnsFalse_ForUnknownOrEmpty(string? input)
    {
        FirstMovieSpeakerPresets.TryGet(input!, out _).Should().BeFalse();
    }

    [Fact]
    public void Get_ThrowsKeyNotFound_OnUnknown_WithHelpfulMessage()
    {
        var act = () => FirstMovieSpeakerPresets.Get("rama");
        act.Should().Throw<KeyNotFoundException>()
            .WithMessage("*krishna*arjuna*narrator*");
    }

    [Fact]
    public void All_PresetVoiceIds_Are_Distinct()
    {
        FirstMovieSpeakerPresets.All
            .Select(p => p.VoiceId)
            .Distinct(StringComparer.Ordinal)
            .Count()
            .Should().Be(3);
    }

    [Fact]
    public void All_Presets_Use_Same_Provider_So_Mix_Is_Coherent()
    {
        FirstMovieSpeakerPresets.All
            .Select(p => p.ProviderId)
            .Distinct(StringComparer.Ordinal)
            .Should().ContainSingle().Which.Should().Be("indic-tts");
    }
}
