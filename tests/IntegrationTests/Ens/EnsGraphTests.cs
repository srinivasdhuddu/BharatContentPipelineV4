// E34 — Emergent Narrative System.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Ens;

[Trait("Phase", "Real-Ens-E34")]
public sealed class EnsGraphTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<EnsBeat> Beats() => ImmutableArray.Create(
        new EnsBeat("b1", "inciting", "founders-arc", "bharat-classical", "AA"),
        new EnsBeat("b2", "rising", "founders-arc", "bharat-classical", "BB"),
        new EnsBeat("b3", "climax", "founders-arc", "bharat-classical", "CC"));

    private static ImmutableArray<EnsEdge> Edges() => ImmutableArray.Create(
        new EnsEdge("b1", "b2", "leads-to"),
        new EnsEdge("b2", "b3", "leads-to"));

    private static EnsGraphReceipt SignedGraph() =>
        EnsGraphSigner.Sign(
            EnsGraphSigner.Assemble("graph-001", "founders-arc", "bharat-classical", Beats(), Edges()),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = SignedGraph();
        EnsGraphSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EnsGraphReceipt.SchemaTag);
        r.BeatCount.Should().Be(3);
        r.EdgeCount.Should().Be(2);
    }

    [Fact]
    public void Determinism()
    {
        var a = SignedGraph();
        var b = SignedGraph();
        a.GraphHashBlake2b.Should().Be(b.GraphHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Empty_Edges_Allowed()
    {
        var r = EnsGraphSigner.Sign(
            EnsGraphSigner.Assemble("g", "s", "n", Beats(), ImmutableArray<EnsEdge>.Empty), D, E, N);
        EnsGraphSigner.Verify(r, E, N).Should().BeTrue();
        r.EdgeCount.Should().Be(0);
    }

    [Fact]
    public void Refuses_Empty_GraphId()
    {
        Action a = () => EnsGraphSigner.Assemble("", "s", "n", Beats(), Edges());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|graph-id-empty");
    }

    [Fact]
    public void Refuses_Empty_Beats()
    {
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", ImmutableArray<EnsBeat>.Empty, Edges());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|beats-empty");
    }

    [Fact]
    public void Refuses_Duplicate_BeatId()
    {
        var dup = Beats().Add(new EnsBeat("b1", "duplicate", "s", "n", "ZZ"));
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", dup, ImmutableArray<EnsEdge>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|beat-id-duplicate");
    }

    [Fact]
    public void Refuses_Edge_To_Unknown_Beat()
    {
        var bad = ImmutableArray.Create(new EnsEdge("b1", "b99", "leads-to"));
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", Beats(), bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|edge-to-unknown-beat");
    }

    [Fact]
    public void Refuses_Edge_From_Unknown_Beat()
    {
        var bad = ImmutableArray.Create(new EnsEdge("b99", "b1", "leads-to"));
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", Beats(), bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|edge-from-unknown-beat");
    }

    [Fact]
    public void Refuses_Self_Loop()
    {
        var bad = ImmutableArray.Create(new EnsEdge("b1", "b1", "leads-to"));
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", Beats(), bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|edge-self-loop");
    }

    [Fact]
    public void Refuses_Beat_With_Empty_Fields()
    {
        var bad = ImmutableArray.Create(new EnsBeat("b1", "", "s", "n", "AA"));
        Action a = () => EnsGraphSigner.Assemble("g", "s", "n", bad, ImmutableArray<EnsEdge>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.graph|beat-kind-empty");
    }

    [Fact]
    public void Tamper_BeatCount_Breaks_Verify()
    {
        var r = SignedGraph();
        EnsGraphSigner.Verify(r with { BeatCount = r.BeatCount + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_Merkle_Breaks_Verify()
    {
        var r = SignedGraph();
        var flipped = r.BeatsMerkleHashBlake2b[0] == 'A' ? 'B' : 'A';
        var bad = r with { BeatsMerkleHashBlake2b = flipped + r.BeatsMerkleHashBlake2b[1..] };
        EnsGraphSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_Edges_Different_Merkle()
    {
        var a = EnsGraphSigner.Assemble("g", "s", "n", Beats(), Edges());
        var b = EnsGraphSigner.Assemble("g", "s", "n", Beats(), ImmutableArray.Create(new EnsEdge("b1", "b3", "leads-to")));
        a.EdgesMerkleHashBlake2b.Should().NotBe(b.EdgesMerkleHashBlake2b);
    }
}
