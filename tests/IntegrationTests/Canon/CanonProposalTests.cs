// E17.C5 — Canon proposal emission (KAN-284).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Canon.V1.Corpus;
using SharedLibrary.Intelligence.Canon.V1.Entry;
using SharedLibrary.Intelligence.Canon.V1.Link;
using SharedLibrary.Intelligence.Canon.V1.Proposal;
using Xunit;

namespace IntegrationTests.Canon;

[Trait("Phase", "Real-Canon-C5")]
public sealed class CanonProposalTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonEntry Entry(string id, string arch) =>
        CanonEntrySigner.Sign(CanonEntrySigner.Assemble(id, "bharat", arch, 0), D, E, N);
    private static CanonLink Link(string from, string to, long a) =>
        CanonLinkSigner.Sign(CanonLinkSigner.Assemble(from, to, "echoes", a), D, E, N);

    private static CanonCorpus HeroCorpus()
    {
        var entries = ImmutableArray.Create(
            Entry("rama", "archetype.hero"),
            Entry("hanuman", "archetype.hero"),
            Entry("sita", "archetype.partner"));
        var links = ImmutableArray.Create(
            Link("sita", "rama", 400),
            Link("hanuman", "rama", 100),
            Link("rama", "hanuman", 200));
        return CanonCorpusSigner.Sign(CanonCorpusSigner.Assemble(entries, links, E, N), D, E, N);
    }

    [Fact]
    public void Top_Match_Has_Highest_Affinity()
    {
        var props = CanonProposer.Propose(HeroCorpus(), "archetype.hero", D, E, N);
        props.Length.Should().Be(2);
        props[0].EntryId.Should().Be("rama");
        props[0].AffinityMicro.Should().Be(500);
        props[1].EntryId.Should().Be("hanuman");
        props[1].AffinityMicro.Should().Be(200);
    }

    [Fact]
    public void All_Proposals_Verify()
    {
        var props = CanonProposer.Propose(HeroCorpus(), "archetype.hero", D, E, N);
        props.All(p => CanonProposer.Verify(p, E, N)).Should().BeTrue();
    }

    [Fact]
    public void Cil1_NeverGates_True_Required()
    {
        var p = CanonProposer.Propose(HeroCorpus(), "archetype.hero", D, E, N)[0];
        CanonProposer.Verify(p with { NeverGatesDeterminism = false }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Cil3_Counterfactual_Has_Alt()
    {
        var props = CanonProposer.Propose(HeroCorpus(), "archetype.hero", D, E, N);
        props[0].CounterfactualReason.Should().Be("cinema.canon.proposal|entry:rama|affinity:500|alt:200");
        props[1].CounterfactualReason.Should().Be("cinema.canon.proposal|entry:hanuman|affinity:200|alt:500");
    }

    [Fact]
    public void Single_Match_Alt_None()
    {
        var props = CanonProposer.Propose(HeroCorpus(), "archetype.partner", D, E, N);
        props.Length.Should().Be(1);
        props[0].CounterfactualReason.Should().EndWith("|alt:none");
    }

    [Fact]
    public void No_Match_Returns_Empty()
    {
        CanonProposer.Propose(HeroCorpus(), "archetype.unknown", D, E, N).Length.Should().Be(0);
    }

    [Fact]
    public void Refuses_Corpus_Unsigned()
    {
        var c = HeroCorpus() with { SignatureHex = "" };
        Action a = () => CanonProposer.Propose(c, "archetype.hero", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.canon.lookup|corpus-unsigned");
    }

    [Fact]
    public void Tamper_Affinity_Breaks_Verify()
    {
        var p = CanonProposer.Propose(HeroCorpus(), "archetype.hero", D, E, N)[0];
        CanonProposer.Verify(p with { AffinityMicro = p.AffinityMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Two_Runs_Match()
    {
        var c = HeroCorpus();
        var a = CanonProposer.Propose(c, "archetype.hero", D, E, N);
        var b = CanonProposer.Propose(c, "archetype.hero", D, E, N);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].ProposalHashBlake2b.Should().Be(b[i].ProposalHashBlake2b);
            a[i].SignatureHex.Should().Be(b[i].SignatureHex);
        }
    }

    [Fact]
    public void Schema_And_CorpusHash_Carry()
    {
        var c = HeroCorpus();
        var props = CanonProposer.Propose(c, "archetype.hero", D, E, N);
        props.All(p => p.Schema == CanonProposal.SchemaTag).Should().BeTrue();
        props.All(p => p.CorpusHashBlake2b == c.CorpusHashBlake2b).Should().BeTrue();
    }
}
