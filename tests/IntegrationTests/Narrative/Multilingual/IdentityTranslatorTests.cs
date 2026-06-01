using System;
using FluentAssertions;
using SharedLibrary.Narrative.Multilingual;
using Xunit;

namespace IntegrationTests.Narrative.Multilingual;

/// <summary>BNOS Commit 10 — tests for <see cref="IdentityTranslator"/>.</summary>
public class IdentityTranslatorTests
{
    private static readonly ITranslator Tx = IdentityTranslator.Instance;

    [Fact]
    public void Same_Source_And_Target_PassesThrough_Unchanged()
    {
        Tx.Translate("hello", "en-IN", "en-IN").Should().Be("hello");
    }

    [Fact]
    public void Same_Source_And_Target_Is_Case_Insensitive()
    {
        Tx.Translate("hello", "en-IN", "EN-IN").Should().Be("hello");
    }

    [Fact]
    public void Different_Languages_Tag_With_Target_Code()
    {
        Tx.Translate("hello", "en-IN", "hi-IN").Should().Be("[hi-IN] hello");
    }

    [Fact]
    public void Empty_Text_Stays_Empty()
    {
        Tx.Translate("", "en-IN", "hi-IN").Should().Be("");
    }

    [Fact]
    public void Determinism_Same_Input_Same_Output()
    {
        var a = Tx.Translate("desperation", "en-IN", "te-IN");
        var b = Tx.Translate("desperation", "en-IN", "te-IN");
        a.Should().Be(b);
    }

    [Theory]
    [InlineData(null, "en-IN", "hi-IN")]
    public void Null_Text_Throws(string? text, string src, string tgt)
    {
        Action act = () => Tx.Translate(text!, src, tgt);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("hi", "", "hi-IN")]
    [InlineData("hi", "en-IN", "")]
    [InlineData("hi", "  ", "hi-IN")]
    public void Blank_Codes_Throw(string text, string src, string tgt)
    {
        Action act = () => Tx.Translate(text, src, tgt);
        act.Should().Throw<ArgumentException>();
    }
}
