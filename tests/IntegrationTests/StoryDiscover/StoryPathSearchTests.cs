// E16.D4 — Story path search (KAN-277).

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StoryDiscover.V1.Edge;
using SharedLibrary.Intelligence.StoryDiscover.V1.Graph;
using SharedLibrary.Intelligence.StoryDiscover.V1.Node;
using SharedLibrary.Intelligence.StoryDiscover.V1.Search;
using Xunit;

namespace IntegrationTests.StoryDiscover;

[Trait("Phase", "Real-StoryDiscover-D4")]
public sealed class StoryPathSearchTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static StoryNode Node(string id) =>
        StoryNodeSigner.Sign(StoryNodeSigner.Assemble(id, "e", "act", 0), D, E, N);

    private static StoryEdge Edge(string from, string to, long w) =>
        StoryEdgeSigner.Sign(StoryEdgeSigner.Assemble(from, to, "follows", w), D, E, N);

    private static StoryGraph Build(ImmutableArray<StoryNode> nodes, ImmutableArray<StoryEdge> edges) =>
        StoryGraphSigner.Sign(StoryGraphSigner.Assemble(nodes, edges, E, N), D, E, N);

    private static StoryGraph LinearAndBranch()
    {
        // n0 -> n1 (100), n0 -> n2 (50), n1 -> n3 (200), n2 -> n3 (10).
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"), Node("n2"), Node("n3"));
        var edges = ImmutableArray.Create(
            Edge("n0", "n1", 100),
            Edge("n0", "n2", 50),
            Edge("n1", "n3", 200),
            Edge("n2", "n3", 10));
        return Build(nodes, edges);
    }

    [Fact]
    public void Ranks_Best_Score_First()
    {
        var g = LinearAndBranch();
        var paths = StoryPathSearch.RankPaths(g, "n0", maxDepth: 4, E, N);
        paths[0].PathNodeIds.Should().BeEquivalentTo(new[] { "n0", "n1", "n3" }, o => o.WithStrictOrdering());
        paths[0].ScoreMicro.Should().Be(300);
        paths.Select(p => p.ScoreMicro).Should().BeInDescendingOrder();
    }

    [Fact]
    public void Terminal_Paths_Reach_Leaf()
    {
        var g = LinearAndBranch();
        var paths = StoryPathSearch.RankPaths(g, "n0", maxDepth: 4, E, N);
        paths.Should().HaveCount(2);
        paths.All(p => p.PathNodeIds[^1] == "n3").Should().BeTrue();
    }

    [Fact]
    public void Max_Depth_Cuts_Off_Mid_Path()
    {
        var g = LinearAndBranch();
        var paths = StoryPathSearch.RankPaths(g, "n0", maxDepth: 1, E, N);
        paths.Should().HaveCount(2);
        paths.All(p => p.PathNodeIds.Length == 2).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Two_Runs_Identical()
    {
        var g = LinearAndBranch();
        var a = StoryPathSearch.RankPaths(g, "n0", 4, E, N);
        var b = StoryPathSearch.RankPaths(g, "n0", 4, E, N);
        a.Length.Should().Be(b.Length);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].ScoreMicro.Should().Be(b[i].ScoreMicro);
            a[i].PathNodeIds.Should().BeEquivalentTo(b[i].PathNodeIds, o => o.WithStrictOrdering());
        }
    }

    [Fact]
    public void Refuses_Graph_Unsigned()
    {
        var g = LinearAndBranch() with { SignatureHex = "" };
        Action a = () => StoryPathSearch.RankPaths(g, "n0", 2, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.search|graph-unsigned");
    }

    [Fact]
    public void Refuses_Root_Missing()
    {
        var g = LinearAndBranch();
        Action a = () => StoryPathSearch.RankPaths(g, "zz", 2, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.search|root-missing");
    }

    [Fact]
    public void Refuses_Max_Depth_NonPositive()
    {
        var g = LinearAndBranch();
        Action a = () => StoryPathSearch.RankPaths(g, "n0", 0, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.story.discover.search|max-depth-non-positive");
    }

    [Fact]
    public void Tie_Broken_By_Ordinal_Path()
    {
        // n0 -> n1 (100), n0 -> n2 (100). Both depth 1 paths score 100; tie-break ordinal.
        var nodes = ImmutableArray.Create(Node("n0"), Node("n1"), Node("n2"));
        var edges = ImmutableArray.Create(Edge("n0", "n1", 100), Edge("n0", "n2", 100));
        var g = Build(nodes, edges);
        var paths = StoryPathSearch.RankPaths(g, "n0", 1, E, N);
        paths[0].PathNodeIds[^1].Should().Be("n1");
        paths[1].PathNodeIds[^1].Should().Be("n2");
    }
}
