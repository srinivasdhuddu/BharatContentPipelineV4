using System;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pins <see cref="DefaultMultiObjectiveScorer"/>.</summary>
public sealed class DefaultMultiObjectiveScorerTests
{
    private static NarrativeGraph HealthyLinear()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,           60, "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,         120, "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_rising",    NodeType.Linear, NarrativePhase.RisingConflict,   90, "tense",  new[] { "hero", "villain" }, NodePayload.Empty),
            new NarrativeNode("n_conflict",   NodeType.Linear, NarrativePhase.Conflict,       90, "fear",   new[] { "hero", "villain" }, NodePayload.Empty),
            new NarrativeNode("n_peak",       NodeType.Linear, NarrativePhase.Peak,           45, "fear",   new[] { "hero", "villain" }, NodePayload.Empty),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution,     30, "relief", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",     "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup",    "n_rising",     EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_rising",   "n_conflict",   EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_conflict", "n_peak",       EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_peak",     "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    [Fact]
    public void Empty_Graph_Returns_Zero_Score()
    {
        var graph = new NarrativeGraph(Array.Empty<NarrativeNode>(), Array.Empty<NarrativeEdge>());
        DefaultMultiObjectiveScorer.Instance.Score(graph).Should().Be(MultiObjectiveScore.Zero);
    }

    [Fact]
    public void Healthy_Graph_Has_All_Phases_Audience_Fit_One()
    {
        var s = DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear());
        s.AudienceFit.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Healthy_Graph_Has_Full_Intent_Fit_When_All_Beats_Have_Characters()
    {
        var s = DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear());
        s.IntentFit.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void No_Memory_Threads_Yields_Memory_Closure_One()
    {
        DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear())
            .MemoryClosure.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Healthy_Graph_All_Nodes_Connected_Yields_Consistency_One()
    {
        DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear())
            .NarrativeConsistency.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Hero_Appears_In_All_Beats_Counts_As_Arc_Complete()
    {
        var s = DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear());
        // hero appears 6×, villain 3× — both ≥ 2 → 2/2 = 1.0.
        s.CharacterArcCompleteness.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void Score_Is_Deterministic_Across_Repeats()
    {
        var a = DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear());
        var b = DefaultMultiObjectiveScorer.Instance.Score(HealthyLinear());
        a.Should().Be(b);
    }

    [Fact]
    public void Score_Throws_On_Null_Graph()
    {
        Action act = () => DefaultMultiObjectiveScorer.Instance.Score(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
