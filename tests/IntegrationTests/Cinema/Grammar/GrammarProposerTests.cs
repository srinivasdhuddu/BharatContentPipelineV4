// E18.G5 — Shot proposal emission (KAN-291).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Book;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Proposal;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Rule;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G5")]
public sealed class GrammarProposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static GrammarRule R(string id, string beat, long w, string framing = "framing.close", string movement = "movement.push-in") =>
        GrammarRuleSigner.Sign(GrammarRuleSigner.Assemble(id, beat, framing, movement, w), D, E, N);

    private static GrammarBook Book() =>
        GrammarBookSigner.Sign(GrammarBookSigner.Assemble(
            ImmutableArray.Create(
                R("r1", "beat.climax", 400_000),
                R("r2", "beat.climax", 700_000, "framing.wide", "movement.dolly"),
                R("r3", "beat.open", 300_000),
                R("r4", "beat.climax", 700_000, "framing.medium", "movement.handheld")),
            E, N), D, E, N);

    [Fact]
    public void Proposals_All_Sign_And_Verify()
    {
        var props = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        props.Length.Should().Be(3);
        foreach (var p in props)
            GrammarProposer.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Proposals_Mirror_Matching_Rules()
    {
        var props = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        props.Select(p => p.RuleId).OrderBy(s => s, StringComparer.Ordinal).ToArray()
            .Should().BeEquivalentTo(new[] { "r1", "r2", "r4" });
        props.All(p => p.BeatTag == "beat.climax").Should().BeTrue();
        props.All(p => p.NeverGatesDeterminism).Should().BeTrue();
    }

    [Fact]
    public void Proposals_Bind_Book_Hash()
    {
        var b = Book();
        var props = GrammarProposer.Propose(b, "beat.climax", D, E, N);
        props.All(p => p.BookHashBlake2b == b.BookHashBlake2b).Should().BeTrue();
    }

    [Fact]
    public void Counterfactual_Names_Best_Alternative()
    {
        var props = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        var r1 = props.Single(p => p.RuleId == "r1");
        // best alt for r1 is r2 (weight 700_000, ordinal-first vs r4).
        r1.CounterfactualReason.Should().Be("cinema.cinema.grammar.proposal|rule:r1|weight:400000|alt:r2");
        var r2 = props.Single(p => p.RuleId == "r2");
        // for r2, best other is r4 (same weight 700k, ordinal r4 > r1=400k so r4 wins by weight)
        r2.CounterfactualReason.Should().Be("cinema.cinema.grammar.proposal|rule:r2|weight:700000|alt:r4");
    }

    [Fact]
    public void Empty_Beat_Match_Returns_Empty()
    {
        GrammarProposer.Propose(Book(), "beat.unknown", D, E, N).Length.Should().Be(0);
    }

    [Fact]
    public void Refuses_Book_Unsigned()
    {
        var b = Book() with { SignatureHex = "" };
        Action a = () => GrammarProposer.Propose(b, "beat.climax", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.proposal|book-unsigned");
    }

    [Fact]
    public void Refuses_Beat_Empty()
    {
        Action a = () => GrammarProposer.Propose(Book(), "", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.proposal|beat-tag-empty");
    }

    [Fact]
    public void Determinism_Same_Hashes()
    {
        var a = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        var b = GrammarProposer.Propose(Book(), "beat.climax", D, E, N);
        a.Select(p => p.ProposalHashBlake2b).ToArray()
            .Should().Equal(b.Select(p => p.ProposalHashBlake2b).ToArray());
    }

    [Fact]
    public void Single_Match_Counterfactual_Alt_None()
    {
        var props = GrammarProposer.Propose(Book(), "beat.open", D, E, N);
        props.Length.Should().Be(1);
        props[0].CounterfactualReason.Should().Be("cinema.cinema.grammar.proposal|rule:r3|weight:300000|alt:none");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var p = GrammarProposer.Propose(Book(), "beat.open", D, E, N)[0];
        GrammarProposer.Verify(p with { WeightMicro = p.WeightMicro + 1 }, E, N).Should().BeFalse();
    }
}
