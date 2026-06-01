// E18.G2 — Grammar rule primitive (KAN-287).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G2")]
public sealed class GrammarRuleTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static GrammarRule Make() =>
        GrammarRuleSigner.Sign(GrammarRuleSigner.Assemble("r01", "beat.climax", "framing.close", "movement.push-in", 800), D, E, N);

    [Fact] public void Schema_Versioned() => Make().Schema.Should().Be("cinema.cinema.grammar.rule.v1");
    [Fact] public void Sign_Verify_Roundtrip() => GrammarRuleSigner.Verify(Make(), E, N).Should().BeTrue();
    [Fact] public void Tamper_Weight_Breaks() => GrammarRuleSigner.Verify(Make() with { WeightMicro = 801 }, E, N).Should().BeFalse();
    [Fact] public void Tamper_Beat_Breaks() => GrammarRuleSigner.Verify(Make() with { BeatTag = "beat.open" }, E, N).Should().BeFalse();

    [Fact] public void Refuses_Rule_Id_Empty()
    {
        Action a = () => GrammarRuleSigner.Assemble(" ", "b", "f", "m", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.rule|rule-id-empty");
    }
    [Fact] public void Refuses_Beat_Empty()
    {
        Action a = () => GrammarRuleSigner.Assemble("r", "", "f", "m", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.rule|beat-tag-empty");
    }
    [Fact] public void Refuses_Framing_Empty()
    {
        Action a = () => GrammarRuleSigner.Assemble("r", "b", "", "m", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.rule|framing-tag-empty");
    }
    [Fact] public void Refuses_Movement_Empty()
    {
        Action a = () => GrammarRuleSigner.Assemble("r", "b", "f", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.rule|movement-tag-empty");
    }
    [Fact] public void Refuses_Weight_Negative()
    {
        Action a = () => GrammarRuleSigner.Assemble("r", "b", "f", "m", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.rule|weight-negative");
    }
}
