using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;
using SharedLibrary.Narrative.Mutation;
using SharedLibrary.Narrative.State;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative.Memory;

/// <summary>BNOS Commit 15 — pins the memory-closure validators (Open at end-of-graph + dangling foreshadow).</summary>
public sealed class MemoryClosureValidatorTests
{
    private static NodePayload Tag(params (string k, string v)[] kv) =>
        new(Tags: kv.ToImmutableDictionary(p => p.k, p => p.v));

    private static (NarrativeGraph graph, IReadOnlyList<NarrativeState> trajectory) BuildLinear(
        params NarrativeNode[] nodes)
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
            traj.Add(new NarrativeState(t, ImmutableArray.Create(n.Id),
                EnergyState.Neutral,
                ImmutableDictionary<string, CharacterState>.Empty));
        }
        return (g, traj);
    }

    [Fact]
    public void MemoryClosure_Is_Soft_Fail_With_Locked_Label()
    {
        var v = new MemoryClosureValidator();
        v.HardFail.Should().BeFalse();
        v.Label.Should().Be(ValidatorLabelMapper.LabelUnresolvedThread);
    }

    [Fact]
    public void MemoryClosure_Silent_When_Not_At_End_Of_Graph()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var v = new MemoryClosureValidator();
        // Mid-trajectory snapshot — only the first state.
        v.Inspect(g, new List<NarrativeState> { traj[0] }, traj[0]).Should().BeNull();
    }

    [Fact]
    public void MemoryClosure_Silent_When_All_Threads_Resolved()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("payoff",NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, Tag(("memory.payoff", "gun"))));
        var v = new MemoryClosureValidator();
        v.Inspect(g, traj, traj[^1]).Should().BeNull();
    }

    [Fact]
    public void MemoryClosure_Raises_When_Thread_Open_At_End_Of_Graph()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var v = new MemoryClosureValidator();
        var diag = v.Inspect(g, traj, traj[^1]);
        diag.Should().NotBeNull();
        diag!.Should().Contain("'gun'");
        diag.Should().Contain("Unresolved");
    }

    [Fact]
    public void MemoryClosure_Silent_With_No_Threads()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Hook, 30, "calm", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        new MemoryClosureValidator().Inspect(g, traj, traj[^1]).Should().BeNull();
    }

    [Fact]
    public void MemoryClosure_Is_Deterministic()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var v = new MemoryClosureValidator();
        var d1 = v.Inspect(g, traj, traj[^1]);
        var d2 = v.Inspect(g, traj, traj[^1]);
        d1.Should().Be(d2);
    }

    // ─── DanglingForeshadowValidator ──────────────────────────────────────

    [Fact]
    public void Dangling_Is_Soft_Fail_With_Locked_Label()
    {
        var v = new DanglingForeshadowValidator();
        v.HardFail.Should().BeFalse();
        v.Label.Should().Be(ValidatorLabelMapper.LabelDanglingForeshadow);
    }

    [Fact]
    public void Dangling_Raises_When_Window_Elapsed_Without_Payoff()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"), ("memory.window", "30"))),
            new NarrativeNode("a",     NodeType.Linear, NarrativePhase.Conflict, 60, "fear", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));

        var v = new DanglingForeshadowValidator();
        // Inspect at the point well past the 30s window.
        var diag = v.Inspect(g, traj, traj[^1]);
        diag.Should().NotBeNull();
        diag!.Should().Contain("Dangling");
        diag.Should().Contain("'gun'");
        diag.Should().Contain("window=30s");
    }

    [Fact]
    public void Dangling_Silent_When_Window_Not_Yet_Elapsed()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"), ("memory.window", "600"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var v = new DanglingForeshadowValidator();
        v.Inspect(g, traj, traj[^1]).Should().BeNull();
    }

    [Fact]
    public void Dangling_Silent_When_No_Window_Declared()
    {
        var (g, traj) = BuildLinear(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var v = new DanglingForeshadowValidator();
        v.Inspect(g, traj, traj[^1]).Should().BeNull();
    }
}
