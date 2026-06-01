using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pins <see cref="ParetoSelector"/>.</summary>
public sealed class ParetoSelectorTests
{
    private static NarrativeGraph EmptyGraph() =>
        new(Array.Empty<NarrativeNode>(), Array.Empty<NarrativeEdge>());

    private static GraphVariant V(string label) => new(EmptyGraph(), label, label);

    [Fact]
    public void Empty_Candidates_Returns_Null()
    {
        var sel = ParetoSelector.Select(
            new List<(GraphVariant, MultiObjectiveScore)>(),
            MultiObjectiveWeights.Default);
        sel.Should().BeNull();
    }

    [Fact]
    public void Single_Candidate_Wins_Trivially()
    {
        var v = V("only");
        var s = MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.5);
        var sel = ParetoSelector.Select(new[] { (v, s) }, MultiObjectiveWeights.Default);
        sel.Should().NotBeNull();
        sel!.Variant.MutatorLabel.Should().Be("only");
        sel.Frontier.Should().HaveCount(1);
    }

    [Fact]
    public void Dominated_Variants_Are_Dropped_From_Frontier()
    {
        var dominated = (V("dom"),    MultiObjectiveScore.Create(0.4, 0.4, 0.4, 0.4, 0.4));
        var winner    = (V("winner"), MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.5));
        var sel = ParetoSelector.Select(new[] { dominated, winner }, MultiObjectiveWeights.Default);
        sel!.Variant.MutatorLabel.Should().Be("winner");
        sel.Frontier.Should().HaveCount(1);
    }

    [Fact]
    public void Pareto_Frontier_Keeps_Mutually_Nondominated_Variants()
    {
        var a = (V("a"), MultiObjectiveScore.Create(0.6, 0.4, 0.5, 0.5, 0.5));
        var b = (V("b"), MultiObjectiveScore.Create(0.4, 0.6, 0.5, 0.5, 0.5));
        var sel = ParetoSelector.Select(new[] { a, b }, MultiObjectiveWeights.Default);
        sel!.Frontier.Should().HaveCount(2);
    }

    [Fact]
    public void Tie_Break_Prefers_Earliest_Input()
    {
        var s = MultiObjectiveScore.Create(0.5, 0.5, 0.5, 0.5, 0.5);
        var sel = ParetoSelector.Select(new[] { (V("first"), s), (V("second"), s) }, MultiObjectiveWeights.Default);
        sel!.Variant.MutatorLabel.Should().Be("first");
    }

    [Fact]
    public void Highest_Weighted_Score_Wins_Among_Frontier()
    {
        // Both nondominated, but "wins-on-weight" has more mass on a high-weight axis.
        var a = (V("a"), MultiObjectiveScore.Create(0.9, 0.1, 0.5, 0.5, 0.5)); // 0.25*0.9 + 0.25*0.1 + ... = 0.625
        var b = (V("b"), MultiObjectiveScore.Create(0.1, 0.9, 0.5, 0.5, 0.5)); // 0.25*0.1 + 0.25*0.9 + ... = 0.625
        var c = (V("c"), MultiObjectiveScore.Create(0.5, 0.5, 0.9, 0.5, 0.5)); // ... 0.20*0.9 = +0.08 = 0.65
        var sel = ParetoSelector.Select(new[] { a, b, c }, MultiObjectiveWeights.Default);
        sel!.Variant.MutatorLabel.Should().Be("c");
    }

    [Fact]
    public void Select_Throws_On_Null_Inputs()
    {
        Action a = () => ParetoSelector.Select(null!, MultiObjectiveWeights.Default);
        Action b = () => ParetoSelector.Select(new List<(GraphVariant, MultiObjectiveScore)>(), null!);
        a.Should().Throw<ArgumentNullException>();
        b.Should().Throw<ArgumentNullException>();
    }
}
