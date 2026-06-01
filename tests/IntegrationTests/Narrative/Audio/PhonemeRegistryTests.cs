using System;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using Xunit;

namespace IntegrationTests.Narrative.Audio;

/// <summary>BNOS Commit 10 — tests for <see cref="PhonemeRegistry"/>.</summary>
public class PhonemeRegistryTests
{
    private static readonly PhonemeRegistry Reg = PhonemeRegistry.WithEmbeddedDefaults();

    [Theory]
    [InlineData("en-IN")]
    [InlineData("hi-IN")]
    [InlineData("te-IN")]
    public void GetPhonemeSet_NonEmpty_For_Initial_Three(string code)
    {
        Reg.GetPhonemeSet(code).Should().NotBeEmpty();
        Reg.GetSilencePhoneme(code).Should().Be("_");
    }

    [Fact]
    public void GetPhonemeSet_Is_Deterministic()
    {
        var a = Reg.GetPhonemeSet("hi-IN");
        var b = Reg.GetPhonemeSet("hi-IN");
        a.Should().Equal(b);
    }

    [Fact]
    public void Different_Languages_Have_Different_Sets()
    {
        var en = Reg.GetPhonemeSet("en-IN");
        var hi = Reg.GetPhonemeSet("hi-IN");
        en.Should().NotEqual(hi);
    }

    [Fact]
    public void FindUnknownSymbols_Returns_Only_Symbols_Outside_Inventory()
    {
        // English inventory contains "K" but NOT "क".
        var unknown = Reg.FindUnknownSymbols("en-IN", new[] { "K", "T", "क", "_" });
        unknown.Should().Equal("क");
    }

    [Fact]
    public void FindUnknownSymbols_Empty_When_All_Known()
    {
        Reg.FindUnknownSymbols("en-IN", new[] { "K", "T", "_" }).Should().BeEmpty();
    }

    [Fact]
    public void Get_On_Unknown_Language_Throws()
    {
        Action act = () => Reg.GetPhonemeSet("xx-XX");
        act.Should().Throw<System.Collections.Generic.KeyNotFoundException>();
    }

    [Fact]
    public void Ctor_Rejects_Null_Registry()
    {
        Action act = () => new PhonemeRegistry(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
