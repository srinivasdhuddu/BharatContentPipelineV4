// E25 — Story DSL.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDsl.V1;
using Xunit;

namespace IntegrationTests.StoryDsl;

[Trait("Phase", "Real-Dsl-E25")]
public sealed class StoryDslTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void Parse_Canonical_Example()
    {
        var p = StoryDslParser.Parse("30s reflective Karna loyalty Tamil");
        p.DurationSeconds.Should().Be(30);
        p.MoodTag.Should().Be("reflective");
        p.CharacterTag.Should().Be("karna");
        p.VirtueTag.Should().Be("loyalty");
        p.LanguageTag.Should().Be("tamil");
        p.NormalizedSource.Should().Be("30s reflective karna loyalty tamil");
        p.Schema.Should().Be(StoryDslPlanIntent.SchemaTag);
    }

    [Fact]
    public void Plan_Verifies()
    {
        var p = StoryDslParser.Sign(StoryDslParser.Parse("60s heroic Arjuna courage Hindi"), D, E, N);
        StoryDslParser.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Across_Whitespace_And_Case()
    {
        var a = StoryDslParser.Sign(StoryDslParser.Parse("30s reflective Karna loyalty Tamil"), D, E, N);
        var b = StoryDslParser.Sign(StoryDslParser.Parse("  30s   REFLECTIVE  karna LOYALTY tamil  "), D, E, N);
        a.PlanHashBlake2b.Should().Be(b.PlanHashBlake2b);
        a.SourceHashBlake2b.Should().Be(b.SourceHashBlake2b);
    }

    [Fact]
    public void Different_Inputs_Produce_Different_Plans()
    {
        var a = StoryDslParser.Sign(StoryDslParser.Parse("30s reflective Karna loyalty Tamil"), D, E, N);
        var b = StoryDslParser.Sign(StoryDslParser.Parse("30s reflective Karna loyalty Hindi"), D, E, N);
        a.PlanHashBlake2b.Should().NotBe(b.PlanHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Source()
    {
        Action a = () => StoryDslParser.Parse("   ");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|source-text-empty");
    }

    [Fact]
    public void Refuses_Wrong_Token_Count()
    {
        Action a = () => StoryDslParser.Parse("30s reflective karna loyalty");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|token-count-mismatch");
    }

    [Fact]
    public void Refuses_Malformed_Duration()
    {
        Action a = () => StoryDslParser.Parse("30 reflective karna loyalty tamil");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|duration-malformed");
        Action b = () => StoryDslParser.Parse("xs reflective karna loyalty tamil");
        b.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|duration-malformed");
    }

    [Fact]
    public void Refuses_Non_Positive_Duration()
    {
        Action a = () => StoryDslParser.Parse("0s reflective karna loyalty tamil");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|duration-non-positive");
    }

    [Fact]
    public void Refuses_Unknown_Mood()
    {
        Action a = () => StoryDslParser.Parse("30s zany karna loyalty tamil");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|mood-unknown");
    }

    [Fact]
    public void Refuses_Unknown_Character()
    {
        Action a = () => StoryDslParser.Parse("30s reflective gandalf loyalty tamil");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|character-unknown");
    }

    [Fact]
    public void Refuses_Unknown_Virtue()
    {
        Action a = () => StoryDslParser.Parse("30s reflective karna patience tamil");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|virtue-unknown");
    }

    [Fact]
    public void Refuses_Unknown_Language()
    {
        Action a = () => StoryDslParser.Parse("30s reflective karna loyalty klingon");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.dsl.plan|language-unknown");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var p = StoryDslParser.Sign(StoryDslParser.Parse("30s reflective Karna loyalty Tamil"), D, E, N);
        StoryDslParser.Verify(p with { DurationSeconds = 60 }, E, N).Should().BeFalse();
    }
}
