// E16.D6 — Story discovery reseal end-to-end (KAN-279). Closes KAN-187.

using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using SharedLibrary.Intelligence.StoryDiscover.V1.Proposal;
using SharedLibrary.Intelligence.StoryDiscover.V1.Search;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D6")]
public sealed class StoryDiscoveryResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // 4-node fixture: e0 open -> e1 rise -> e2 climax -> e3 resolve,
    // plus shortcut e0 -> e2 (skipping rise) and side branch e1 -> e3.
    private static StoryGraph FourActFixture()
    {
        var nodes = ImmutableArray.Create(
            StoryNodeSigner.Sign(StoryNodeSigner.Assemble("e0", "hero", "open", 100_000), D, E, N),
            StoryNodeSigner.Sign(StoryNodeSigner.Assemble("e1", "hero", "rise", 250_000), D, E, N),
            StoryNodeSigner.Sign(StoryNodeSigner.Assemble("e2", "hero", "climax", 900_000), D, E, N),
            StoryNodeSigner.Sign(StoryNodeSigner.Assemble("e3", "hero", "resolve", 400_000), D, E, N));
        var edges = ImmutableArray.Create(
            StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("e0", "e1", "follows", 200), D, E, N),
            StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("e1", "e2", "follows", 400), D, E, N),
            StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("e2", "e3", "follows", 300), D, E, N),
            StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("e0", "e2", "shortcut", 100), D, E, N),
            StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble("e1", "e3", "shortcut", 50), D, E, N));
        return StoryGraphSigner.Sign(StoryGraphSigner.Assemble(nodes, edges, E, N), D, E, N);
    }

    [Fact]
    public void Graph_Verifies()
    {
        var g = FourActFixture();
        StoryGraphSigner.Verify(g, E, N).Should().BeTrue();
    }

    [Fact]
    public void Top_Path_Is_Full_Arc_e0_e1_e2_e3()
    {
        var g = FourActFixture();
        var props = StoryDiscoveryProposer.Propose(g, "e0", maxDepth: 5, D, E, N);
        props[0].PathNodeIds.Should().BeEquivalentTo(new[] { "e0", "e1", "e2", "e3" }, o => o.WithStrictOrdering());
        props[0].ScoreMicro.Should().Be(900);
    }

    [Fact]
    public void All_Proposals_Verify_Signed()
    {
        var g = FourActFixture();
        var props = StoryDiscoveryProposer.Propose(g, "e0", 5, D, E, N);
        props.All(p => StoryDiscoveryProposer.Verify(p, E, N)).Should().BeTrue();
        props.Length.Should().BeGreaterOrEqualTo(3);
    }

    [Fact]
    public void All_Proposals_Carry_NeverGatesDeterminism_True()
    {
        var g = FourActFixture();
        var props = StoryDiscoveryProposer.Propose(g, "e0", 5, D, E, N);
        props.All(p => p.NeverGatesDeterminism).Should().BeTrue();
    }

    [Fact]
    public void All_Proposals_Carry_Counterfactual()
    {
        var g = FourActFixture();
        var props = StoryDiscoveryProposer.Propose(g, "e0", 5, D, E, N);
        props.All(p => p.CounterfactualReason.StartsWith("cinema.story.discover.proposal|score:") &&
                       p.CounterfactualReason.Contains("|path:") &&
                       p.CounterfactualReason.Contains("|alt:")).Should().BeTrue();
    }

    [Fact]
    public void Reseal_Determinism_Two_Runs_Match()
    {
        var g = FourActFixture();
        var a = StoryDiscoveryProposer.Propose(g, "e0", 5, D, E, N);
        var b = StoryDiscoveryProposer.Propose(g, "e0", 5, D, E, N);
        a.Length.Should().Be(b.Length);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].ProposalHashBlake2b.Should().Be(b[i].ProposalHashBlake2b);
            a[i].SignatureHex.Should().Be(b[i].SignatureHex);
        }
    }

    [Fact]
    public void Tamper_Edge_Weight_Breaks_Graph()
    {
        var g = FourActFixture();
        var tampered = g with { Edges = g.Edges.SetItem(0, g.Edges[0] with { WeightMicro = g.Edges[0].WeightMicro + 1 }) };
        StoryGraphSigner.Verify(tampered, E, N).Should().BeFalse();
    }
}
