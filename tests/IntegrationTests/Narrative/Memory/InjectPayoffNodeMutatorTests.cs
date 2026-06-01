using System;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;
using SharedLibrary.Narrative.Mutation;
using Xunit;

namespace IntegrationTests.Narrative.Memory;

/// <summary>BNOS Commit 15 — pins <see cref="InjectPayoffNodeMutator"/>.</summary>
public sealed class InjectPayoffNodeMutatorTests
{
    private static NodePayload Tag(params (string k, string v)[] kv) =>
        new(Tags: kv.ToImmutableDictionary(p => p.k, p => p.v));

    private static NarrativeGraph SeedWithOpenThread()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,       30, "wonder", new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,      60, "calm",   new[] { "hero", "rival" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",  "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup", "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    private static MutationContext MemCtx(string label = "unresolved-thread") =>
        new(ValidatorLabel: label, CurrentTimeSeconds: 0);

    [Fact]
    public void Label_Is_Locked()
    {
        new InjectPayoffNodeMutator().Label.Should().Be(InjectPayoffNodeMutator.LabelConst);
        InjectPayoffNodeMutator.LabelConst.Should().Be("inject-payoff-node");
    }

    [Fact]
    public void CanApply_True_For_UnresolvedThread_When_Open_Thread_Exists()
    {
        new InjectPayoffNodeMutator().CanApply(SeedWithOpenThread(), MemCtx()).Should().BeTrue();
    }

    [Fact]
    public void CanApply_True_For_DanglingForeshadow_Label()
    {
        new InjectPayoffNodeMutator().CanApply(SeedWithOpenThread(), MemCtx("dangling-foreshadow"))
            .Should().BeTrue();
    }

    [Fact]
    public void CanApply_False_For_NonMemory_Label()
    {
        new InjectPayoffNodeMutator().CanApply(SeedWithOpenThread(), MemCtx("tension-collapse"))
            .Should().BeFalse();
    }

    [Fact]
    public void CanApply_False_When_No_Open_Thread()
    {
        var nodes = new[]
        {
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Hook, 30, "wonder", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty),
        };
        var g = new NarrativeGraph(nodes, new[] { new NarrativeEdge("a", "b") });
        new InjectPayoffNodeMutator().CanApply(g, MemCtx()).Should().BeFalse();
    }

    [Fact]
    public void Apply_Inserts_Resolution_Phase_Payoff_Node_With_Tag_And_Cast()
    {
        var m = new InjectPayoffNodeMutator();
        var g = SeedWithOpenThread();
        var result = m.Apply(g, MemCtx());

        result.MutatorLabel.Should().Be(InjectPayoffNodeMutator.LabelConst);
        result.MutatedGraph.Nodes.Should().HaveCount(g.Nodes.Count + 1);
        var injected = result.MutatedGraph.Nodes.Single(n => n.Id.StartsWith("injected_payoff_"));
        injected.Phase.Should().Be(NarrativePhase.Resolution);
        injected.Emotion.Should().Be(InjectPayoffNodeMutator.InjectedEmotion);
        injected.DurationSeconds.Should().Be(InjectPayoffNodeMutator.InjectedDurationSeconds);
        injected.Payload.Tags!.Should().ContainKey("memory.payoff").WhoseValue.Should().Be("gun");
        injected.Characters.Should().BeEquivalentTo(new[] { "hero", "rival" });
    }

    [Fact]
    public void Apply_Reroutes_Hard_Edge_Into_Resolution_Onto_Injected_Node()
    {
        var m = new InjectPayoffNodeMutator();
        var g = SeedWithOpenThread();
        var result = m.Apply(g, MemCtx());

        var injected = result.MutatedGraph.Nodes.Single(n => n.Id.StartsWith("injected_payoff_"));
        // Original edge n_setup -> n_resolution must be rewritten to n_setup -> injected.
        result.MutatedGraph.Edges.Should().Contain(e =>
            e.FromNodeId == "n_setup" && e.ToNodeId == injected.Id && e.Dependency == DependencyKind.Hard);
        // And injected -> n_resolution must exist.
        result.MutatedGraph.Edges.Should().Contain(e =>
            e.FromNodeId == injected.Id && e.ToNodeId == "n_resolution"
            && e.Rule == "self-correct/inject-payoff");
        // The original n_setup -> n_resolution edge must be gone.
        result.MutatedGraph.Edges.Should().NotContain(e =>
            e.FromNodeId == "n_setup" && e.ToNodeId == "n_resolution");
    }

    [Fact]
    public void Apply_Throws_When_CanApply_False()
    {
        var m = new InjectPayoffNodeMutator();
        var g = SeedWithOpenThread();
        Action act = () => m.Apply(g, MemCtx("tension-collapse"));
        act.Should().Throw<MutationException>();
    }

    [Fact]
    public void Apply_Is_Deterministic()
    {
        var m = new InjectPayoffNodeMutator();
        var r1 = m.Apply(SeedWithOpenThread(), MemCtx());
        var r2 = m.Apply(SeedWithOpenThread(), MemCtx());
        r1.MutatedGraph.Nodes.Select(n => n.Id).Should().Equal(r2.MutatedGraph.Nodes.Select(n => n.Id));
        r1.MutatedGraph.Edges.Select(e => $"{e.FromNodeId}->{e.ToNodeId}")
            .Should().Equal(r2.MutatedGraph.Edges.Select(e => $"{e.FromNodeId}->{e.ToNodeId}"));
    }

    [Fact]
    public void Default_Strategy_Picks_InjectPayoff_For_Memory_Labels()
    {
        var strat = new DefaultMutationStrategy();
        var result = strat.Repair(SeedWithOpenThread(), MemCtx());
        result.MutatorLabel.Should().Be(InjectPayoffNodeMutator.LabelConst);

        var result2 = strat.Repair(SeedWithOpenThread(), MemCtx("dangling-foreshadow"));
        result2.MutatorLabel.Should().Be(InjectPayoffNodeMutator.LabelConst);
    }
}
