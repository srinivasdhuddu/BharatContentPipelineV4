// E17.C6 — Canon reseal end-to-end (KAN-285). Closes KAN-186.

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

[Trait("Phase", "Real-Canon-C6")]
public sealed class CanonResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonEntry Entry(string id, string arch, long tone) =>
        CanonEntrySigner.Sign(CanonEntrySigner.Assemble(id, "bharat", arch, tone), D, E, N);
    private static CanonLink Link(string from, string to, long a) =>
        CanonLinkSigner.Sign(CanonLinkSigner.Assemble(from, to, "echoes", a), D, E, N);

    // 5-entry bharat canon: rama, sita, hanuman, ravana, dasharatha.
    private static CanonCorpus BharatCanon()
    {
        var entries = ImmutableArray.Create(
            Entry("rama", "archetype.hero", 800_000),
            Entry("hanuman", "archetype.hero", 600_000),
            Entry("sita", "archetype.partner", 700_000),
            Entry("ravana", "archetype.antagonist", -500_000),
            Entry("dasharatha", "archetype.mentor", 200_000));
        var links = ImmutableArray.Create(
            Link("sita", "rama", 400),
            Link("hanuman", "rama", 300),
            Link("dasharatha", "rama", 200),
            Link("rama", "hanuman", 250),
            Link("ravana", "rama", 100));
        return CanonCorpusSigner.Sign(CanonCorpusSigner.Assemble(entries, links, E, N), D, E, N);
    }

    [Fact]
    public void Corpus_Verifies()
    {
        CanonCorpusSigner.Verify(BharatCanon(), E, N).Should().BeTrue();
    }

    [Fact]
    public void Top_Hero_Is_Rama()
    {
        var props = CanonProposer.Propose(BharatCanon(), "archetype.hero", D, E, N);
        props[0].EntryId.Should().Be("rama");
        props[0].AffinityMicro.Should().Be(1000);
    }

    [Fact]
    public void All_Hero_Proposals_Signed_With_NeverGates_And_Counterfactual()
    {
        var props = CanonProposer.Propose(BharatCanon(), "archetype.hero", D, E, N);
        props.All(p => CanonProposer.Verify(p, E, N)).Should().BeTrue();
        props.All(p => p.NeverGatesDeterminism).Should().BeTrue();
        props.All(p => p.CounterfactualReason.StartsWith("cinema.canon.proposal|entry:")).Should().BeTrue();
    }

    [Fact]
    public void Antagonist_Single_Match()
    {
        var props = CanonProposer.Propose(BharatCanon(), "archetype.antagonist", D, E, N);
        props.Length.Should().Be(1);
        props[0].EntryId.Should().Be("ravana");
        props[0].AffinityMicro.Should().Be(0); // no incoming links
    }

    [Fact]
    public void Reseal_Determinism_Two_Runs_Match()
    {
        var c = BharatCanon();
        var a = CanonProposer.Propose(c, "archetype.hero", D, E, N);
        var b = CanonProposer.Propose(c, "archetype.hero", D, E, N);
        a.Length.Should().Be(b.Length);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].ProposalHashBlake2b.Should().Be(b[i].ProposalHashBlake2b);
            a[i].SignatureHex.Should().Be(b[i].SignatureHex);
        }
    }

    [Fact]
    public void Tamper_Link_Breaks_Corpus()
    {
        var c = BharatCanon();
        var t = c with { Links = c.Links.SetItem(0, c.Links[0] with { AffinityMicro = c.Links[0].AffinityMicro + 1 }) };
        CanonCorpusSigner.Verify(t, E, N).Should().BeFalse();
    }
}
