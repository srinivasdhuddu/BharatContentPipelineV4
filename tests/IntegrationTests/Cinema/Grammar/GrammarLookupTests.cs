// E18.G4 — Grammar lookup (KAN-289).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Lookup;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G4")]
public sealed class GrammarLookupTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static GrammarRule Rule(string id, string beat) =>
        GrammarRuleSigner.Sign(GrammarRuleSigner.Assemble(id, beat, "framing.close", "movement.push-in", 500), D, E, N);

    private static GrammarBook Book() =>
        GrammarBookSigner.Sign(GrammarBookSigner.Assemble(
            ImmutableArray.Create(Rule("r2", "beat.climax"), Rule("r1", "beat.climax"), Rule("r3", "beat.open")),
            E, N), D, E, N);

    [Fact]
    public void Match_Returns_Ordinal_Sorted()
    {
        var hits = GrammarLookup.MatchByBeat(Book(), "beat.climax", E, N);
        hits.Length.Should().Be(2);
        hits[0].RuleId.Should().Be("r1");
        hits[1].RuleId.Should().Be("r2");
    }

    [Fact]
    public void Match_Empty_When_No_Beat()
    {
        GrammarLookup.MatchByBeat(Book(), "beat.unknown", E, N).Length.Should().Be(0);
    }

    [Fact]
    public void Refuses_Book_Unsigned()
    {
        var b = Book() with { SignatureHex = "" };
        Action a = () => GrammarLookup.MatchByBeat(b, "beat.climax", E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.lookup|book-unsigned");
    }

    [Fact]
    public void Refuses_Beat_Empty()
    {
        Action a = () => GrammarLookup.MatchByBeat(Book(), "", E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.lookup|beat-tag-empty");
    }

    [Fact]
    public void Single_Match_Singular()
    {
        var hits = GrammarLookup.MatchByBeat(Book(), "beat.open", E, N);
        hits.Length.Should().Be(1);
        hits[0].RuleId.Should().Be("r3");
    }

    [Fact]
    public void Determinism_Two_Runs_Match()
    {
        var b = Book();
        var a = GrammarLookup.MatchByBeat(b, "beat.climax", E, N);
        var c = GrammarLookup.MatchByBeat(b, "beat.climax", E, N);
        a.Length.Should().Be(c.Length);
        for (int i = 0; i < a.Length; i++) a[i].RuleHashBlake2b.Should().Be(c[i].RuleHashBlake2b);
    }
}
