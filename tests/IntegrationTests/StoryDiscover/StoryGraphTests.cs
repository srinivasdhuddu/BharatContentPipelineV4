// E16.D3 — Story graph assembly (KAN-276).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D3")]
public sealed class StoryGraphTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static StoryNode Node(string id, string act = "act", long mood = 0) =>
        StoryNodeSigner.Sign(StoryNodeSigner.Assemble(id, "e", act, mood), D, E, N);

    private static StoryEdge Edge(string from, string to, long w = 100) =>
        StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble(from, to, "follows", w), D, E, N);

    private static StoryGraph Signed()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"), Node("n2"));
        var edges = ImmutableArray.Create(Edge("n0", "n1"), Edge("n1", "n2"));
        return StoryGraphSigner.Sign(StoryGraphSigner.Assemble(nodes, edges, E, N), D, E, N);
    }

    [Fact]
    public void Signed_Verifies()
    {
        var g = Signed();
        StoryGraphSigner.Verify(g, E, N).Should().BeTrue();
        g.Schema.Should().Be(StoryGraph.SchemaTag);
        g.Nodes.Length.Should().Be(3);
        g.Edges.Length.Should().Be(2);
    }

    [Fact]
    public void Refuses_Nodes_Default()
    {
        Action a = () => StoryGraphSigner.Assemble(default, ImmutableArray<StoryEdge>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|nodes-default");
    }

    [Fact]
    public void Refuses_Nodes_Empty()
    {
        Action a = () => StoryGraphSigner.Assemble(ImmutableArray<StoryNode>.Empty, ImmutableArray<StoryEdge>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|nodes-empty");
    }

    [Fact]
    public void Refuses_Edges_Default()
    {
        Action a = () => StoryGraphSigner.Assemble(ImmutableArray.Create(Node("n")), default, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|edges-default");
    }

    [Fact]
    public void Refuses_Node_Id_Duplicate()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n0"));
        Action a = () => StoryGraphSigner.Assemble(nodes, ImmutableArray<StoryEdge>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|node-id-duplicate");
    }

    [Fact]
    public void Refuses_Node_Unsigned()
    {
        var bad = Node("n0") with { SignatureHex = "" };
        var nodes = ImmutableArray.Create(bad);
        Action a = () => StoryGraphSigner.Assemble(nodes, ImmutableArray<StoryEdge>.Empty, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|node-unsigned");
    }

    [Fact]
    public void Refuses_Edge_Unsigned()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"));
        var bad = Edge("n0", "n1") with { SignatureHex = "" };
        Action a = () => StoryGraphSigner.Assemble(nodes, ImmutableArray.Create(bad), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|edge-unsigned");
    }

    [Fact]
    public void Refuses_Edge_References_Missing_Node()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"));
        var dangling = Edge("n0", "n2");
        Action a = () => StoryGraphSigner.Assemble(nodes, ImmutableArray.Create(dangling), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.graph|edge-references-missing-node");
    }

    [Fact]
    public void Tamper_Node_Mood_Breaks_Verify()
    {
        var g = Signed();
        var t = g with { Nodes = g.Nodes.SetItem(0, g.Nodes[0] with { MoodMicro = g.Nodes[0].MoodMicro + 1 }) };
        StoryGraphSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Two_Signs_Same_Hash()
    {
        var a = Signed();
        var b = Signed();
        a.GraphHashBlake2b.Should().Be(b.GraphHashBlake2b);
    }
}
