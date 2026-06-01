using System;
using System.IO;
using FluentAssertions;
using SharedLibrary.Narrative.Multilingual;
using Xunit;

namespace IntegrationTests.Narrative.Multilingual;

/// <summary>BNOS Commit 10 — tests for <see cref="LanguageProfileLoader"/>.</summary>
public class LanguageProfileLoaderTests
{
    [Theory]
    [InlineData("en-IN", "Latin", true)]
    [InlineData("hi-IN", "Devanagari", false)]
    [InlineData("te-IN", "Telugu", false)]
    public void LoadEmbedded_ReturnsValidProfile_For_Each_Initial_Language(
        string code, string expectedScript, bool expectedLatin)
    {
        var profile = LanguageProfileLoader.LoadEmbedded(code);

        profile.Code.Should().Be(code);
        profile.Script.Should().Be(expectedScript);
        profile.IsLatinScript.Should().Be(expectedLatin);
        profile.IsRtl.Should().BeFalse();
        profile.SilencePhoneme.Should().Be("_");
        profile.Phonemes.Should().NotBeEmpty();
        profile.Phonemes.Should().Contain("_");
        profile.DisplayName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void LoadEmbedded_Throws_FileNotFound_For_Unknown_Code()
    {
        Action act = () => LanguageProfileLoader.LoadEmbedded("xx-XX");
        act.Should().Throw<FileNotFoundException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void LoadEmbedded_Rejects_Empty_Code(string code)
    {
        Action act = () => LanguageProfileLoader.LoadEmbedded(code);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void LoadFromJson_Rejects_Empty_Code()
    {
        var json = """{"code":"","displayName":"X","script":"L","silencePhoneme":"_","phonemes":["_"]}""";
        Action act = () => LanguageProfileLoader.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>().WithMessage("*code*");
    }

    [Fact]
    public void LoadFromJson_Rejects_Empty_Phonemes()
    {
        var json = """{"code":"x-X","displayName":"X","script":"L","silencePhoneme":"_","phonemes":[]}""";
        Action act = () => LanguageProfileLoader.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>().WithMessage("*phonemes*non-empty*");
    }

    [Fact]
    public void LoadFromJson_Rejects_Duplicate_Phoneme()
    {
        var json = """{"code":"x-X","displayName":"X","script":"L","silencePhoneme":"_","phonemes":["_","A","A"]}""";
        Action act = () => LanguageProfileLoader.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>().WithMessage("*duplicate*A*");
    }

    [Fact]
    public void LoadFromJson_Rejects_Silence_Not_In_Inventory()
    {
        var json = """{"code":"x-X","displayName":"X","script":"L","silencePhoneme":"#","phonemes":["_","A"]}""";
        Action act = () => LanguageProfileLoader.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>().WithMessage("*silencePhoneme*#*");
    }

    [Fact]
    public void LoadFromJson_Rejects_Empty_Phoneme_Entry()
    {
        var json = """{"code":"x-X","displayName":"X","script":"L","silencePhoneme":"_","phonemes":["_"," "]}""";
        Action act = () => LanguageProfileLoader.LoadFromJson(json);
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void LoadEmbedded_Is_Deterministic()
    {
        var a = LanguageProfileLoader.LoadEmbedded("hi-IN");
        var b = LanguageProfileLoader.LoadEmbedded("hi-IN");
        a.Should().BeEquivalentTo(b);
    }
}
