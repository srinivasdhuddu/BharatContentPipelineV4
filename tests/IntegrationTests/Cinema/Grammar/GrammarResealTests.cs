// E18.G6 — Cinematography grammar reseal end-to-end (KAN-292).
// Closes KAN-188.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Lookup;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Proposal;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Shot;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G6")]
public sealed class GrammarResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ShotPrimitive Shot(string id, string framing = "framing.close", string movement = "movement.push-in") =>
        ShotPrimitiveSigner.Sign(
            ShotPrimitiveSigner.Assemble(id, framing, 50_000_000L, movement, 2_000_000L),
            D, E, N);

    private static GrammarRule Rule(string id, string beat, long w, string framing = "framing.close", string movement = "movement.push-in") =>
        GrammarRuleSigner.Sign(GrammarRuleSigner.Assemble(id, beat, framing, movement, w), D, E, N);

    private static GrammarBook Book() =>
        GrammarBookSigner.Sign(GrammarBookSigner.Assemble(
            ImmutableArray.Create(
                Rule("r-open-1", "beat.open", 300_000),
                Rule("r-climax-1", "beat.climax", 600_000, "framing.close", "movement.push-in"),
                Rule("r-climax-2", "beat.climax", 800_000, "framing.wide", "movement.dolly"),
                Rule("r-close-1", "beat.close", 400_000, "framing.medium", "movement.handheld")),
            E, N), D, E, N);

    [Fact]
    public void Full_Chain_Verifies()
    {
        var shot = Shot("shot-1");
        ShotPrimitiveSigner.Verify(shot, E, N).Should().BeTrue();
        var book = Book();
        GrammarBookSigner.Verify(book, E, N).Should().BeTrue();
        var hits = GrammarLookup.MatchByBeat(book, "beat.climax", E, N);
        hits.Length.Should().Be(2);
        var props = GrammarProposer.Propose(book, "beat.climax", D, E, N);
        props.Length.Should().Be(2);
        props.All(p => GrammarProposer.Verify(p, E, N)).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Reproduces_Identical_Proposal_Hashes()
    {
        var a = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        var b = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        a.Select(p => p.ProposalHashBlake2b).ToArray()
            .Should().Equal(b.Select(p => p.ProposalHashBlake2b).ToArray());
    }

    [Fact]
    public void All_Beats_Yield_Proposals()
    {
        var book = Book();
        GrammarProposer.Propose(book, "beat.open", D, E, N).Length.Should().Be(1);
        GrammarProposer.Propose(book, "beat.climax", D, E, N).Length.Should().Be(2);
        GrammarProposer.Propose(book, "beat.close", D, E, N).Length.Should().Be(1);
    }

    [Fact]
    public void Unknown_Beat_Yields_Empty()
    {
        GrammarProposer.Propose(Book(), "beat.ghost", D, E, N).Length.Should().Be(0);
    }

    [Fact]
    public void Tamper_Book_Breaks_Lookup()
    {
        var b = Book() with { SignatureHex = "" };
        Action a = () => GrammarLookup.MatchByBeat(b, "beat.climax", E, N);
        a.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Tamper_Rule_Refused_At_Book_Assembly()
    {
        var bad = Rule("r-x", "beat.x", 100_000) with { WeightMicro = 999_999 };
        Action a = () => GrammarBookSigner.Assemble(ImmutableArray.Create(bad), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.book|rule-unsigned");
    }

    [Fact]
    public void CIL1_Proposals_Never_Gate_Determinism()
    {
        var props = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        props.All(p => p.NeverGatesDeterminism).Should().BeTrue();
    }

    [Fact]
    public void CIL3_Counterfactual_Present_On_Every_Proposal()
    {
        var props = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        props.All(p => p.CounterfactualReason.StartsWith("cinema.cinema.grammar.proposal|rule:")
                       && p.CounterfactualReason.Contains("|alt:")).Should().BeTrue();
    }

    [Fact]
    public void Reseal_Closes_KAN188()
    {
        var book = Book();
        foreach (var beat in new[] { "beat.open", "beat.climax", "beat.close" })
        {
            var props = GrammarProposer.Propose(book, beat, D, E, N);
            props.All(p => GrammarProposer.Verify(p, E, N)).Should().BeTrue();
        }
    }
}
