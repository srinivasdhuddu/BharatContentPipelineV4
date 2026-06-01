using System.Collections.Generic;
using System.Collections.Immutable;
using FluentAssertions;
using SharedLibrary.Narrative.Audience;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative.Audience;

/// <summary>BNOS Commit 14 — pins both audience-driven validators.</summary>
public sealed class AudienceValidatorsTests
{
    private static (NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory) BuildAndReplay(
        int totalSeconds, params NarrativeNode[] nodes)
    {
        var edges = new List<NarrativeEdge>();
        for (var i = 0; i < nodes.Length - 1; i++)
            edges.Add(new NarrativeEdge(nodes[i].Id, nodes[i + 1].Id));
        var g = new NarrativeGraph(nodes, edges);

        var traj = new List<NarrativeState>();
        var t = 0;
        foreach (var n in nodes)
        {
            t += n.DurationSeconds;
            traj.Add(State(t, n.Id));
        }
        if (totalSeconds > t)
            traj.Add(new NarrativeState(totalSeconds, ImmutableArray<string>.Empty,
                EnergyState.Neutral, ImmutableDictionary<string, CharacterState>.Empty));
        return (g, traj);
    }

    private static NarrativeState State(int t, params string[] activeNodes) =>
        new(
            CurrentTimeSeconds: t,
            ActiveNodeIds: activeNodes.ToImmutableArray(),
            Energy: EnergyState.Neutral,
            Characters: ImmutableDictionary<string, CharacterState>.Empty);

    // ─── AudienceDisengagementValidator ────────────────────────────────────

    [Fact]
    public void Disengagement_Is_Soft_Fail_With_Locked_Label()
    {
        var v = new AudienceDisengagementValidator();
        v.HardFail.Should().BeFalse();
        v.Label.Should().Be(ValidatorLabelMapper.LabelAudienceDisengagement);
    }

    [Fact]
    public void Disengagement_Silent_Before_Activation_Gate()
    {
        var (graph, _) = BuildAndReplay(60,
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, NodePayload.Empty));
        var v = new AudienceDisengagementValidator(afterSeconds: 600);
        v.Inspect(graph, new List<NarrativeState>(), State(60, "a")).Should().BeNull();
    }

    [Fact]
    public void Disengagement_Raises_When_Engagement_Below_Floor()
    {
        // 12 calm Setup beats — engagement decays steadily.
        var nodes = new NarrativeNode[12];
        for (var i = 0; i < 12; i++)
            nodes[i] = new NarrativeNode($"n{i}", NodeType.Linear, NarrativePhase.Setup, 90, "calm", new[] { "h" }, NodePayload.Empty);
        var (g, traj) = BuildAndReplay(1200, nodes);

        var v = new AudienceDisengagementValidator(engagementFloor: 0.40, afterSeconds: 300);
        var diag = v.Inspect(g, traj, traj[^1]);
        diag.Should().NotBeNull();
        diag!.Should().Contain("disengagement");
    }

    [Fact]
    public void Disengagement_Silent_When_Engagement_Healthy()
    {
        var (g, traj) = BuildAndReplay(800,
            new NarrativeNode("hk", NodeType.Linear, NarrativePhase.Hook,     30, "wonder", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("rs", NodeType.Linear, NarrativePhase.RisingConflict, 60, "fear",  new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("cf", NodeType.Linear, NarrativePhase.Conflict, 90, "fear",   new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("pk", NodeType.Linear, NarrativePhase.Peak,     60, "ecstasy",new[] { "h" }, NodePayload.Empty));

        var v = new AudienceDisengagementValidator(engagementFloor: 0.30, afterSeconds: 300);
        v.Inspect(g, traj, traj[^1]).Should().BeNull();
    }

    [Fact]
    public void Disengagement_Is_Deterministic()
    {
        var (g, traj) = BuildAndReplay(1000,
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup, 90, "calm", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Setup, 90, "calm", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("c", NodeType.Linear, NarrativePhase.Setup, 90, "calm", new[] { "h" }, NodePayload.Empty));

        var v = new AudienceDisengagementValidator(engagementFloor: 0.45, afterSeconds: 300);
        var d1 = v.Inspect(g, traj, traj[^1]);
        var d2 = v.Inspect(g, traj, traj[^1]);
        d1.Should().Be(d2);
    }

    // ─── CognitiveOverloadValidator ────────────────────────────────────────

    [Fact]
    public void Overload_Is_Soft_Fail_With_Locked_Label()
    {
        var v = new CognitiveOverloadValidator();
        v.HardFail.Should().BeFalse();
        v.Label.Should().Be(ValidatorLabelMapper.LabelCognitiveOverload);
    }

    [Fact]
    public void Overload_Silent_Below_Ceiling()
    {
        var (g, traj) = BuildAndReplay(600,
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup, 30, "calm", new[] { "h" }, NodePayload.Empty));
        var v = new CognitiveOverloadValidator(overloadCeiling: 0.80, afterSeconds: 300);
        v.Inspect(g, traj, traj[^1]).Should().BeNull();
    }

    [Fact]
    public void Overload_Raises_When_Above_Ceiling()
    {
        // High dialogue density × Conflict phases drives load up fast.
        var nodes = new NarrativeNode[15];
        for (var i = 0; i < 15; i++)
            nodes[i] = new NarrativeNode($"n{i}", NodeType.Linear, NarrativePhase.Conflict, 60, "tension",
                new[] { "a", "b", "c", "d", "e" }, NodePayload.Empty);
        var (g, traj) = BuildAndReplay(1200, nodes);

        var v = new CognitiveOverloadValidator(overloadCeiling: 0.50, afterSeconds: 100);
        var diag = v.Inspect(g, traj, traj[^1]);
        diag.Should().NotBeNull();
        diag!.Should().Contain("overload");
    }

    [Fact]
    public void Overload_Custom_Ceiling_Honoured()
    {
        var (g, traj) = BuildAndReplay(600,
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Conflict, 60, "tension", new[] { "h", "v" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Conflict, 60, "tension", new[] { "h", "v" }, NodePayload.Empty));

        var slack = new CognitiveOverloadValidator(overloadCeiling: 0.99, afterSeconds: 100);
        slack.Inspect(g, traj, traj[^1]).Should().BeNull();

        var tight = new CognitiveOverloadValidator(overloadCeiling: 0.05, afterSeconds: 100);
        tight.Inspect(g, traj, traj[^1]).Should().NotBeNull();
    }
}
