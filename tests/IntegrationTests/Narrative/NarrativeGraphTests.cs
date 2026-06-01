using System;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using Xunit;

namespace IntegrationTests.Narrative;

public sealed class NarrativeGraphTests
{
    private static NarrativeNode N(string id, int dur = 60) =>
        NarrativeNode.Sequential(id, NarrativePhase.Setup, dur, "calm");

    [Fact]
    public void Constructor_RejectsDuplicateNodeIds()
    {
        Action act = () => new NarrativeGraph(
            new[] { N("a"), N("a") },
            Array.Empty<NarrativeEdge>());

        act.Should().Throw<ArgumentException>().WithMessage("*Duplicate*");
    }

    [Fact]
    public void Constructor_RejectsNonPositiveDuration()
    {
        Action act = () => new NarrativeGraph(
            new[] { N("a", dur: 0) },
            Array.Empty<NarrativeEdge>());

        act.Should().Throw<ArgumentException>().WithMessage("*non-positive*");
    }

    [Fact]
    public void Constructor_RejectsEdgeWithUnknownEndpoint()
    {
        Action act = () => new NarrativeGraph(
            new[] { N("a") },
            new[] { new NarrativeEdge("a", "ghost") });

        act.Should().Throw<ArgumentException>().WithMessage("*ToNodeId*");
    }

    [Fact]
    public void Constructor_RejectsSelfLoop()
    {
        Action act = () => new NarrativeGraph(
            new[] { N("a") },
            new[] { new NarrativeEdge("a", "a") });

        act.Should().Throw<ArgumentException>().WithMessage("*self-loop*");
    }

    [Fact]
    public void Constructor_RejectsCycle()
    {
        Action act = () => new NarrativeGraph(
            new[] { N("a"), N("b"), N("c") },
            new[]
            {
                new NarrativeEdge("a", "b"),
                new NarrativeEdge("b", "c"),
                new NarrativeEdge("c", "a"),
            });

        act.Should().Throw<ArgumentException>().WithMessage("*cycle*");
    }

    [Fact]
    public void Roots_ReturnsNodesWithNoIncomingHardEdges()
    {
        var graph = new NarrativeGraph(
            new[] { N("a"), N("b"), N("c") },
            new[]
            {
                new NarrativeEdge("a", "c"),
                new NarrativeEdge("b", "c"),
            });

        graph.Roots.Should().HaveCount(2);
        graph.Roots.Select(r => r.Id).Should().BeEquivalentTo(new[] { "a", "b" });
    }
}
