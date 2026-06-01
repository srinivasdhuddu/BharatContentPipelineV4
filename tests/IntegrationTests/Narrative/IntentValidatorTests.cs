using System.Collections.Generic;
using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.Script;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative;

/// <summary>
/// BNOS Commit 13 — locks <see cref="IntentValidator"/> behaviour: silent on no-intent,
/// silent before the activation gate, raises diagnostics when measured energy diverges
/// from intent stakes/urgency, and is purely deterministic.
/// </summary>
public sealed class IntentValidatorTests
{
    private static NarrativeGraph TrivialGraph()
    {
        var nodes = new[]
        {
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup,    5, "calm",    new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Conflict, 5, "tension", new[] { "h" }, NodePayload.Empty),
        };
        return new NarrativeGraph(nodes, new[] { new NarrativeEdge("a", "b") });
    }

    private static NarrativeState State(int t, double tension, double conflict) =>
        new(
            CurrentTimeSeconds: t,
            ActiveNodeIds: ImmutableArray<string>.Empty,
            Energy: new EnergyState(tension, conflict, 0.0),
            Characters: ImmutableDictionary<string, CharacterState>.Empty);

    [Fact]
    public void Inspect_Returns_Null_When_No_Intent()
    {
        var v = new IntentValidator();
        v.Inspect(TrivialGraph(), new List<NarrativeState>(), State(900, 0.05, 0.05))
            .Should().BeNull();
    }

    [Fact]
    public void Inspect_Returns_Null_Before_Activation_Gate()
    {
        var intent = NarrativeIntent.Create("t", "c", stakesLevel: 0.95, urgency: 0.95, emotionalWeight: 0.5);
        var v = new IntentValidator(intent, tolerance: 0.20, afterSeconds: 600);

        v.Inspect(TrivialGraph(), new List<NarrativeState>(), State(599, 0.05, 0.05))
            .Should().BeNull(because: "we don't punish the opening setup");
    }

    [Fact]
    public void Inspect_Raises_Stakes_Mismatch_When_Tension_Below_Stakes()
    {
        var intent = NarrativeIntent.Create("loyalty over ambition", "son vs uncle", 0.95, 0.30, 0.5);
        var v = new IntentValidator(intent, tolerance: 0.20, afterSeconds: 600);

        var diag = v.Inspect(TrivialGraph(), new List<NarrativeState>(), State(900, 0.10, 0.50));

        diag.Should().NotBeNull();
        diag!.Should().Contain("stakes mismatch");
        diag.Should().Contain("plan stakes=0.95");
        diag.Should().Contain("loyalty over ambition");
    }

    [Fact]
    public void Inspect_Raises_Urgency_Mismatch_When_Stakes_Match_But_Conflict_Lags()
    {
        var intent = NarrativeIntent.Create("t", "c", stakesLevel: 0.40, urgency: 0.90, emotionalWeight: 0.5);
        var v = new IntentValidator(intent, tolerance: 0.20, afterSeconds: 600);

        // Tension fine; conflict lagging.
        var diag = v.Inspect(TrivialGraph(), new List<NarrativeState>(), State(900, 0.50, 0.10));

        diag.Should().NotBeNull();
        diag!.Should().Contain("urgency mismatch");
    }

    [Fact]
    public void Inspect_Returns_Null_When_Energy_Matches_Intent()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.80, 0.70, 0.5);
        var v = new IntentValidator(intent, tolerance: 0.20, afterSeconds: 600);

        v.Inspect(TrivialGraph(), new List<NarrativeState>(), State(900, 0.85, 0.75))
            .Should().BeNull();
    }

    [Fact]
    public void Inspect_Honours_Custom_Tolerance()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.50, 0.50, 0.5);

        // Slack tolerance — even a big gap passes.
        var slack = new IntentValidator(intent, tolerance: 0.99, afterSeconds: 0);
        slack.Inspect(TrivialGraph(), new List<NarrativeState>(), State(10, 0.0, 0.0))
            .Should().BeNull();

        // Tight tolerance — a tiny gap raises.
        var tight = new IntentValidator(intent, tolerance: 0.01, afterSeconds: 0);
        tight.Inspect(TrivialGraph(), new List<NarrativeState>(), State(10, 0.0, 0.0))
            .Should().NotBeNull();
    }

    [Fact]
    public void Validator_Is_Deterministic_Same_Input_Same_Output()
    {
        var intent = NarrativeIntent.Create("t", "c", 0.95, 0.95, 0.5);
        var v = new IntentValidator(intent, 0.20, 600);
        var s = State(900, 0.10, 0.10);
        var g = TrivialGraph();
        var d1 = v.Inspect(g, new List<NarrativeState>(), s);
        var d2 = v.Inspect(g, new List<NarrativeState>(), s);
        d1.Should().Be(d2);
    }

    [Fact]
    public void Label_Is_IntentStakesMismatch()
    {
        new IntentValidator().Label.Should().Be(ValidatorLabelMapper.LabelIntentStakesMismatch);
    }

    [Fact]
    public void HardFail_Is_False()
    {
        new IntentValidator().HardFail.Should().BeFalse();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Constructor_Rejects_OutOfRange_Tolerance(double bad)
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() =>
            new IntentValidator(intent: null, tolerance: bad));
    }

    [Fact]
    public void Constructor_Rejects_Negative_AfterSeconds()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() =>
            new IntentValidator(intent: null, tolerance: 0.3, afterSeconds: -1));
    }
}
