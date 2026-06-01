// E22 — End-to-End Provenance Chain.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Prov.V1;
using Xunit;

namespace IntegrationTests.Prov;

[Trait("Phase", "Real-Prov-E22")]
public sealed class ProvenanceChainTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<ProvenanceLink> BuildChain()
    {
        var stages = new[] { "source-asset", "motif", "render-kernel", "mux", "publish" };
        var b = ImmutableArray.CreateBuilder<ProvenanceLink>();
        string prev = "";
        for (int i = 0; i < stages.Length; i++)
        {
            var draft = ProvenanceLinkSigner.Assemble(i, stages[i], $"PAYLOAD-{i}", prev);
            var signed = ProvenanceLinkSigner.Sign(draft, D, E, N);
            b.Add(signed);
            prev = signed.LinkHashBlake2b;
        }
        return b.ToImmutable();
    }

    [Fact]
    public void Five_Stage_Chain_Verifies()
    {
        var chain = ProvenanceChainSigner.Sign(ProvenanceChainSigner.Assemble("job-1", BuildChain()), D, E, N);
        ProvenanceChainSigner.Verify(chain, E, N).Should().BeTrue();
        chain.Links.Length.Should().Be(5);
        chain.Schema.Should().Be(ProvenanceChainReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        var a = ProvenanceChainSigner.Sign(ProvenanceChainSigner.Assemble("job-1", BuildChain()), D, E, N);
        var b = ProvenanceChainSigner.Sign(ProvenanceChainSigner.Assemble("job-1", BuildChain()), D, E, N);
        a.ChainHashBlake2b.Should().Be(b.ChainHashBlake2b);
        a.MerkleRootBlake2b.Should().Be(b.MerkleRootBlake2b);
    }

    [Fact]
    public void Genesis_Link_Has_Empty_Prev()
    {
        var chain = BuildChain();
        chain[0].PreviousLinkHashBlake2b.Should().BeEmpty();
    }

    [Fact]
    public void Each_Link_Carries_Previous_Hash()
    {
        var chain = BuildChain();
        for (int i = 1; i < chain.Length; i++)
            chain[i].PreviousLinkHashBlake2b.Should().Be(chain[i - 1].LinkHashBlake2b);
    }

    [Fact]
    public void Link_Verifies()
    {
        var chain = BuildChain();
        foreach (var l in chain) ProvenanceLinkSigner.Verify(l, E, N).Should().BeTrue();
    }

    [Fact]
    public void Refuses_Genesis_With_NonEmpty_Prev()
    {
        Action a = () => ProvenanceLinkSigner.Assemble(0, "stage", "PAY", "abc");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.link|genesis-prev-non-empty");
    }

    [Fact]
    public void Refuses_NonGenesis_With_Empty_Prev()
    {
        Action a = () => ProvenanceLinkSigner.Assemble(1, "stage", "PAY", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.link|non-genesis-prev-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Link_In_Chain()
    {
        var b = BuildChain().ToBuilder();
        b[2] = b[2] with { LinkHashBlake2b = "", SignatureHex = "" };
        Action a = () => ProvenanceChainSigner.Assemble("job-1", b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.chain|link-unsigned");
    }

    [Fact]
    public void Refuses_Broken_Chain_Prev()
    {
        var b = BuildChain().ToBuilder();
        b[3] = b[3] with { PreviousLinkHashBlake2b = "TAMPERED" };
        Action a = () => ProvenanceChainSigner.Assemble("job-1", b.ToImmutable());
        a.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Refuses_Non_Sequential_Index()
    {
        var b = BuildChain().ToBuilder();
        b[3] = b[3] with { LinkIndex = 99 };
        Action a = () => ProvenanceChainSigner.Assemble("job-1", b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.chain|link-index-non-sequential");
    }

    [Fact]
    public void Refuses_Empty_Job_Id()
    {
        Action a = () => ProvenanceChainSigner.Assemble("", BuildChain());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.chain|job-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Links()
    {
        Action a = () => ProvenanceChainSigner.Assemble("job-1", ImmutableArray<ProvenanceLink>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.prov.chain|links-empty");
    }

    [Fact]
    public void Tamper_Merkle_Breaks_Verify()
    {
        var chain = ProvenanceChainSigner.Sign(ProvenanceChainSigner.Assemble("job-1", BuildChain()), D, E, N);
        ProvenanceChainSigner.Verify(chain with { MerkleRootBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }
}
