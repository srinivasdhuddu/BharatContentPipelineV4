using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Multilingual;
using Xunit;

namespace IntegrationTests.Narrative.Multilingual;

/// <summary>BNOS Commit 10 — tests for <see cref="LanguageProfileRegistry"/>.</summary>
public class LanguageProfileRegistryTests
{
    [Fact]
    public void WithEmbeddedDefaults_Loads_The_Initial_Three()
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();

        reg.AllCodes.Should().BeEquivalentTo(new[] { "en-IN", "hi-IN", "te-IN" });
        reg.AllProfiles.Should().HaveCount(3);
    }

    [Fact]
    public void DefaultEmbeddedCodes_Is_Locked_To_The_Initial_Three()
    {
        // §H Initial language set lock — guard against silent reordering or expansion.
        LanguageProfileRegistry.DefaultEmbeddedCodes
            .Should().Equal("en-IN", "hi-IN", "te-IN");
    }

    [Theory]
    [InlineData("en-IN")]
    [InlineData("EN-IN")]
    [InlineData("en-in")]
    public void Get_Is_Case_Insensitive_On_Code(string code)
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();
        reg.Get(code).Code.Should().Be("en-IN");
    }

    [Fact]
    public void Get_Throws_KeyNotFound_For_Unknown_Code()
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();
        Action act = () => reg.Get("xx-XX");
        act.Should().Throw<KeyNotFoundException>().WithMessage("*xx-XX*");
    }

    [Fact]
    public void Get_Rejects_Blank_Code()
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();
        Action act = () => reg.Get("");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TryGet_False_For_Missing_True_For_Present()
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();
        reg.TryGet("hi-IN", out var p).Should().BeTrue();
        p!.Code.Should().Be("hi-IN");
        reg.TryGet("xx-XX", out var miss).Should().BeFalse();
        miss.Should().BeNull();
    }

    [Fact]
    public void Register_Adds_Or_Replaces_By_Code()
    {
        var reg = new LanguageProfileRegistry();
        var profile = new LanguageProfile("ta-IN", "Tamil", "Tamil", false, false, "_",
            new[] { "_", "A" });

        reg.Register(profile);
        reg.Get("ta-IN").DisplayName.Should().Be("Tamil");

        // Replacing — same code, new display name.
        var replacement = profile with { DisplayName = "Tamil (Tamil Nadu)" };
        reg.Register(replacement);
        reg.AllCodes.Should().HaveCount(1);
        reg.Get("ta-IN").DisplayName.Should().Be("Tamil (Tamil Nadu)");
    }

    [Fact]
    public void Register_Rejects_Null()
    {
        var reg = new LanguageProfileRegistry();
        Action act = () => reg.Register(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
