// E18.G3 — Grammar book aggregate (KAN-288).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G3")]
public sealed class GrammarBookTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static GrammarRule Rule(string id, string beat) =>
        GrammarRuleSigner.Sign(GrammarRuleSigner.Assemble(id, beat, "framing.close", "movement.push-in", 500), D, E, N);

    private static GrammarBook Make() =>
        GrammarBookSigner.Sign(GrammarBookSigner.Assemble(ImmutableArray.Create(Rule("r1", "beat.open"), Rule("r2", "beat.climax")), E, N), D, E, N);

    [Fact] public void Schema_Versioned() => Make().Schema.Should().Be("cinema.cinema.grammar.book.v1");
    [Fact] public void Sign_Verify_Roundtrip() => GrammarBookSigner.Verify(Make(), E, N).Should().BeTrue();
    [Fact] public void Tamper_Rule_Breaks_Book()
    {
        var b = Make();
        var bad = b with { Rules = b.Rules.SetItem(0, b.Rules[0] with { WeightMicro = b.Rules[0].WeightMicro + 1 }) };
        GrammarBookSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Refuses_Rules_Default()
    {
        Action a = () => GrammarBookSigner.Assemble(default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.book|rules-default");
    }
    [Fact] public void Refuses_Rules_Empty()
    {
        Action a = () => GrammarBookSigner.Assemble(ImmutableArray<GrammarRule>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.book|rules-empty");
    }
    [Fact] public void Refuses_Rule_Unsigned()
    {
        var unsigned = Rule("r1", "beat.open") with { SignatureHex = "" };
        Action a = () => GrammarBookSigner.Assemble(ImmutableArray.Create(unsigned), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.book|rule-unsigned");
    }
    [Fact] public void Refuses_Rule_Id_Duplicate()
    {
        var rs = ImmutableArray.Create(Rule("r1", "beat.open"), Rule("r1", "beat.close"));
        Action a = () => GrammarBookSigner.Assemble(rs, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.book|rule-id-duplicate");
    }
    [Fact] public void Determinism_Two_Books_Match()
    {
        var b1 = Make();
        var b2 = Make();
        b1.BookHashBlake2b.Should().Be(b2.BookHashBlake2b);
        b1.SignatureHex.Should().Be(b2.SignatureHex);
    }
}
