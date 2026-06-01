// E16.D5 — Story proposal emission (KAN-278).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using SharedLibrary.Intelligence.StoryDiscover.V1.Proposal;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D5")]
public sealed class StoryProposalTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static StoryNode Node(string id) =>
        StoryNodeSigner.Sign(StoryNodeSigner.Assemble(id, "e", "act", 0), D, E, N);
    private static StoryEdge Edge(string from, string to, long w) =>
        StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble(from, to, "follows", w), D, E, N);

    private static StoryGraph BranchGraph()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"), Node("n2"), Node("n3"));
        var edges = ImmutableArray.Create(
            Edge("n0", "n1", 100),
            Edge("n0", "n2", 50),
            Edge("n1", "n3", 200),
            Edge("n2", "n3", 10));
        return StoryGraphSigner.Sign(StoryGraphSigner.Assemble(nodes, edges, E, N), D, E, N);
    }

    [Fact]
    public void Propose_Emits_All_Paths_Signed()
    {
        var g = BranchGraph();
        var props = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        props.Length.Should().Be(2);
        props.All(p => StoryDiscoveryProposer.Verify(p, E, N)).Should().BeTrue();
    }

    [Fact]
    public void Top_Proposal_Has_Best_Score()
    {
        var g = BranchGraph();
        var props = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        props[0].ScoreMicro.Should().Be(300);
        props[0].PathNodeIds.Should().BeEquivalentTo(new[] { "n0", "n1", "n3" }, o => o.WithStrictOrdering());
    }

    [Fact]
    public void Cil1_NeverGatesDeterminism_True()
    {
        var g = BranchGraph();
        var props = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        props.All(p => p.NeverGatesDeterminism).Should().BeTrue();
    }

    [Fact]
    public void Cil3_Counterfactual_Present_With_Alt()
    {
        var g = BranchGraph();
        var props = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        props[0].CounterfactualReason.Should().StartWith("cinema.story.discover.proposal|score:300|path:n0>n1>n3|alt:");
        props[0].CounterfactualReason.Should().Contain("|alt:60");
        props[1].CounterfactualReason.Should().Contain("|alt:300");
    }

    [Fact]
    public void Schema_And_GraphHash_Carry_Through()
    {
        var g = BranchGraph();
        var props = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        props.All(p => p.Schema == StoryProposal.SchemaTag).Should().BeTrue();
        props.All(p => p.GraphHashBlake2b == g.GraphHashBlake2b).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Two_Calls_Identical_Signatures()
    {
        var g = BranchGraph();
        var a = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        var b = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].SignatureHex.Should().Be(b[i].SignatureHex);
            a[i].ProposalHashBlake2b.Should().Be(b[i].ProposalHashBlake2b);
        }
    }

    [Fact]
    public void Tamper_Score_Breaks_Verify()
    {
        var g = BranchGraph();
        var p = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N)[0];
        var t = p with { ScoreMicro = p.ScoreMicro + 1 };
        StoryDiscoveryProposer.Verify(t, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_NeverGates_False_Rejected()
    {
        var g = BranchGraph();
        var p = StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N)[0];
        var t = p with { NeverGatesDeterminism = false };
        StoryDiscoveryProposer.Verify(t, E, N).Should().BeFalse();
    }

    [Fact]
    public void Refuses_Graph_Unsigned()
    {
        var g = BranchGraph() with { SignatureHex = "" };
        Action a = () => StoryDiscoveryProposer.Propose(g, "n0", 4, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.search|graph-unsigned");
    }

    [Fact]
    public void Single_Path_Alt_Is_None()
    {
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"));
        var edges = ImmutableArray.Create(Edge("n0", "n1", 50));
        var g = StoryGraphSigner.Sign(StoryGraphSigner.Assemble(nodes, edges, E, N), D, E, N);
        var props = StoryDiscoveryProposer.Propose(g, "n0", 2, D, E, N);
        props.Length.Should().Be(1);
        props[0].CounterfactualReason.Should().EndWith("|alt:none");
    }
}
