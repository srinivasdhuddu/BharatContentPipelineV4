using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Mutation;

/// <summary>
/// BNOS Commit 13 — locks <see cref="AdjustEnergyForIntentMutator"/> behaviour:
/// no-op without intent, gated on the intent-stakes-mismatch label, boosts
/// tension+conflict deltas proportionally to <see cref="NarrativeIntent.StakesLevel"/>
/// and <see cref="NarrativeIntent.Urgency"/>, and never weakens an existing stronger override.
/// </summary>
public sealed class AdjustEnergyForIntentMutatorTests
{
    private static NarrativeGraph TwoNodeGraph()
    {
        var nodes = new[]
        {
            new NarrativeNode("short", NodeType.Linear, NarrativePhase.Setup,    3, "calm",    new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("long",  NodeType.Linear, NarrativePhase.Conflict, 9, "tension", new[] { "h" }, NodePayload.Empty),
        };
        return new NarrativeGraph(nodes, new[] { new NarrativeEdge("short", "long") });
    }

    private static MutationContext IntentCtx(string? targetNodeId = null) =>
        new(ValidatorLabelMapper.LabelIntentStakesMismatch, CurrentTimeSeconds: 900, TargetNodeId: targetNodeId);

    [Fact]
    public void CanApply_Is_False_Without_Intent()
    {
        var m = new AdjustEnergyForIntentMutator();
        m.CanApply(TwoNodeGraph(), IntentCtx()).Should().BeFalse();
    }

    [Fact]
    public void CanApply_Is_False_For_Other_Validator_Labels()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.9, 0.9, 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);
        m.CanApply(TwoNodeGraph(), new MutationContext("tension-collapse")).Should().BeFalse();
        m.CanApply(TwoNodeGraph(), new MutationContext("low-aesthetic")).Should().BeFalse();
    }

    [Fact]
    public void CanApply_Is_True_For_IntentStakesMismatch_With_Intent()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.9, 0.9, 0.5);
        new AdjustEnergyForIntentMutator(intent).CanApply(TwoNodeGraph(), IntentCtx()).Should().BeTrue();
    }

    [Fact]
    public void Apply_Boosts_Tension_And_Conflict_Proportional_To_Intent()
    {
        var intent = NarrativeIntent.Create("t", "c", stakesLevel: 0.80, urgency: 0.50, emotionalWeight: 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);

        var result = m.Apply(TwoNodeGraph(), IntentCtx());

        result.MutatorLabel.Should().Be(AdjustEnergyForIntentMutator.LabelConst);
        result.AffectedNodeIds.Should().ContainSingle().Which.Should().Be("long");

        var rewritten = result.MutatedGraph.NodeById["long"];
        rewritten.Payload.TensionDeltaOverride.Should().Be(0.80 * AdjustEnergyForIntentMutator.StakesBoostScale);
        rewritten.Payload.ConflictDeltaOverride.Should().Be(0.50 * AdjustEnergyForIntentMutator.UrgencyBoostScale);
    }

    [Fact]
    public void Apply_Targets_Explicit_TargetNodeId_When_Set()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.9, 0.9, 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);

        var result = m.Apply(TwoNodeGraph(), IntentCtx(targetNodeId: "short"));

        result.AffectedNodeIds.Single().Should().Be("short");
    }

    [Fact]
    public void Apply_Picks_Longest_Node_When_No_Target_Hinted()
    {
        // "long" has DurationSeconds=9 vs "short"=3 → longest leverage wins.
        var intent = NarrativeIntent.Create("t", "c", 0.9, 0.9, 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);

        m.Apply(TwoNodeGraph(), IntentCtx()).AffectedNodeIds.Single().Should().Be("long");
    }

    [Fact]
    public void Apply_Preserves_Stronger_Existing_Override()
    {
        // Pre-existing override of 0.50 on tension; intent boost would compute 0.20.
        // Mutator must keep the stronger 0.50.
        var nodes = new[]
        {
            new NarrativeNode("only", NodeType.Linear, NarrativePhase.Conflict, 5, "tension",
                new[] { "h" }, new NodePayload(TensionDeltaOverride: 0.50, ConflictDeltaOverride: null)),
        };
        var graph = new NarrativeGraph(nodes, System.Array.Empty<NarrativeEdge>());
        var intent = NarrativeIntent.Create("t", "c", stakesLevel: 1.0, urgency: 0.50, emotionalWeight: 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);

        var rewritten = m.Apply(graph, IntentCtx()).MutatedGraph.NodeById["only"];
        rewritten.Payload.TensionDeltaOverride.Should().Be(0.50, because: "existing override is stronger than the intent boost");
        rewritten.Payload.ConflictDeltaOverride.Should().Be(0.50 * AdjustEnergyForIntentMutator.UrgencyBoostScale);
    }

    [Fact]
    public void Apply_Throws_When_No_Intent_Wired()
    {
        var m = new AdjustEnergyForIntentMutator();
        Assert.Throws<MutationException>(() => m.Apply(TwoNodeGraph(), IntentCtx()));
    }

    [Fact]
    public void Apply_Is_Deterministic_Same_Input_Same_Output()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.7, 0.8, 0.5);
        var m = new AdjustEnergyForIntentMutator(intent);
        var r1 = m.Apply(TwoNodeGraph(), IntentCtx());
        var r2 = m.Apply(TwoNodeGraph(), IntentCtx());
        r1.AffectedNodeIds.Should().Equal(r2.AffectedNodeIds);
        r1.MutatedGraph.NodeById["long"].Payload.TensionDeltaOverride
            .Should().Be(r2.MutatedGraph.NodeById["long"].Payload.TensionDeltaOverride);
    }

    [Fact]
    public void Default_Strategy_Routes_IntentStakesMismatch_Through_Intent_Mutator_When_Present()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.9, 0.9, 0.5);
        var strat = new DefaultMutationStrategy(new INarrativeMutator[]
        {
            new AdjustEnergyForIntentMutator(intent),
            new AdjustDurationMutator(),
        });

        var result = strat.Repair(TwoNodeGraph(), IntentCtx());
        result.MutatorLabel.Should().Be(AdjustEnergyForIntentMutator.LabelConst);
    }
}
