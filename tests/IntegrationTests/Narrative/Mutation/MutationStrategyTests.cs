using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Mutation;
using Xunit;

namespace IntegrationTests.Narrative.Mutation;

/// <summary>
/// BNOS Commit 8a — tests for the Self-Correction Loop.
/// Pure-logic, no infra.
/// </summary>
public sealed class MutationStrategyTests
{
    // ───────────────────────────────────────────────────────────────────────
    // Builders
    // ───────────────────────────────────────────────────────────────────────

    /// <summary>
    /// 4-node linear graph: hook (calm) → setup (calm, long) → conflict (fear) → resolution (relief).
    /// All edges Hard / Sequential. Models a healthy graph that's still calm-heavy.
    /// </summary>
    private static NarrativeGraph HealthyLinear()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,       60,  "calm",       new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,      120, "calm",       new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_conflict",   NodeType.Linear, NarrativePhase.Conflict,   90,  "fear",       new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution, 30,  "relief",     new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",     "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup",    "n_conflict",   EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_conflict", "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    /// <summary>
    /// Tension-collapsed seed: same as HealthyLinear but with conflict node deleted —
    /// matches the "Cinematic OS Development.docx" §6 failure case exactly.
    /// </summary>
    private static NarrativeGraph TensionCollapsedSeed()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",       NodeType.Linear, NarrativePhase.Hook,       60,  "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",      NodeType.Linear, NarrativePhase.Setup,      120, "calm",   new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_resolution", NodeType.Linear, NarrativePhase.Resolution, 30,  "relief", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",  "n_setup",      EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup", "n_resolution", EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    /// <summary>
    /// Diamond graph for soft-edge reroute tests:
    ///   hook --hard--> setup --hard--> peak
    ///   hook --soft--> filler(calm) --hard--> peak
    /// The filler is a calm Setup-phase node the reroute mutator can bypass.
    /// </summary>
    private static NarrativeGraph DiamondWithFiller()
    {
        var nodes = new[]
        {
            new NarrativeNode("n_hook",   NodeType.Linear, NarrativePhase.Hook,   30,  "calm",    new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_setup",  NodeType.Linear, NarrativePhase.Setup,  60,  "calm",    new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_filler", NodeType.Linear, NarrativePhase.Setup,  30,  "calm",    new[] { "hero" }, NodePayload.Empty),
            new NarrativeNode("n_peak",   NodeType.Linear, NarrativePhase.Peak,   60,  "tension", new[] { "hero" }, NodePayload.Empty),
        };
        var edges = new[]
        {
            new NarrativeEdge("n_hook",   "n_setup",  EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_setup",  "n_peak",   EdgeKind.Sequential, DependencyKind.Hard),
            new NarrativeEdge("n_hook",   "n_filler", EdgeKind.Sequential, DependencyKind.Soft),
            new NarrativeEdge("n_filler", "n_peak",   EdgeKind.Sequential, DependencyKind.Hard),
        };
        return new NarrativeGraph(nodes, edges);
    }

    private static MutationContext TensionCollapse(string? targetNodeId = null) =>
        new(ValidatorLabel: "tension-collapse",
            CurrentTimeSeconds: 900,
            TargetNodeId: targetNodeId,
            DiagnosticMessage: "Mid-story tension collapse at 900s");

    // ───────────────────────────────────────────────────────────────────────
    // InjectConflictNodeMutator
    // ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void InjectConflictNode_Adds_New_Conflict_Phase_Node_Before_Resolution()
    {
        var m = new InjectConflictNodeMutator();
        var graph = TensionCollapsedSeed();

        m.CanApply(graph, TensionCollapse()).Should().BeTrue();
        var result = m.Apply(graph, TensionCollapse());

        result.MutatorLabel.Should().Be("inject-conflict-node");
        result.MutatedGraph.Nodes.Should().HaveCount(graph.Nodes.Count + 1);
        var injected = result.MutatedGraph.Nodes.Single(n => n.Id.StartsWith("inject_"));
        injected.Phase.Should().Be(NarrativePhase.Conflict);
        injected.Emotion.Should().Be(InjectConflictNodeMutator.InjectedEmotion);
        injected.DurationSeconds.Should().Be(InjectConflictNodeMutator.InjectedDurationSeconds);
        injected.Characters.Should().Contain("hero");
        result.AffectedNodeIds.Should().Contain(injected.Id);
    }

    [Fact]
    public void InjectConflictNode_Reroutes_Hard_Sequential_Edge_To_New_Node()
    {
        var m = new InjectConflictNodeMutator();
        var graph = TensionCollapsedSeed();

        var result = m.Apply(graph, TensionCollapse());

        var injectedId = result.MutatedGraph.Nodes.Single(n => n.Id.StartsWith("inject_")).Id;
        // Original "n_setup -> n_resolution" hard edge must now be "n_setup -> inject_001".
        result.MutatedGraph.Edges.Should()
            .ContainSingle(e => e.FromNodeId == "n_setup" && e.ToNodeId == injectedId &&
                                e.Dependency == DependencyKind.Hard)
            .And.NotContain(e => e.FromNodeId == "n_setup" && e.ToNodeId == "n_resolution");
        // And there must be a fresh injected -> n_resolution edge.
        result.MutatedGraph.Edges.Should()
            .ContainSingle(e => e.FromNodeId == injectedId && e.ToNodeId == "n_resolution");
    }

    [Fact]
    public void InjectConflictNode_Honours_Explicit_TargetNodeId()
    {
        var m = new InjectConflictNodeMutator();
        var graph = HealthyLinear();
        var ctx = TensionCollapse(targetNodeId: "n_setup");

        var result = m.Apply(graph, ctx);

        var injectedId = result.MutatedGraph.Nodes.Single(n => n.Id.StartsWith("inject_")).Id;
        result.MutatedGraph.Edges.Should()
            .ContainSingle(e => e.FromNodeId == injectedId && e.ToNodeId == "n_setup");
    }

    [Fact]
    public void InjectConflictNode_Declines_When_ValidatorLabel_Is_Unknown()
    {
        var m = new InjectConflictNodeMutator();
        var ctx = new MutationContext("some-other-failure");
        m.CanApply(HealthyLinear(), ctx).Should().BeFalse();
    }

    [Fact]
    public void InjectConflictNode_Throws_When_Apply_Without_CanApply()
    {
        var m = new InjectConflictNodeMutator();
        var ctx = new MutationContext("some-other-failure");
        var act = () => m.Apply(HealthyLinear(), ctx);
        act.Should().Throw<MutationException>()
            .Which.ValidatorLabel.Should().Be("some-other-failure");
    }

    // ───────────────────────────────────────────────────────────────────────
    // AdjustDurationMutator
    // ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void AdjustDuration_Shrinks_Longest_Setup_Node_By_Default_Factor()
    {
        var m = new AdjustDurationMutator(); // default 0.7, floor 4
        var graph = HealthyLinear(); // n_setup is the longest setup at 120s

        m.CanApply(graph, TensionCollapse()).Should().BeTrue();
        var result = m.Apply(graph, TensionCollapse());

        var setup = result.MutatedGraph.NodeById["n_setup"];
        setup.DurationSeconds.Should().BeLessThan(120);
        setup.DurationSeconds.Should().BeGreaterOrEqualTo(4);
        setup.DurationSeconds.Should().Be((int)Math.Floor(120 * 0.7));
        result.AffectedNodeIds.Should().ContainSingle().Which.Should().Be("n_setup");
    }

    [Fact]
    public void AdjustDuration_Honours_Explicit_TargetNodeId()
    {
        var m = new AdjustDurationMutator(shrinkFactor: 0.5, minDurationSeconds: 4);
        var graph = HealthyLinear();
        var ctx = TensionCollapse(targetNodeId: "n_hook"); // 60s

        var result = m.Apply(graph, ctx);

        result.MutatedGraph.NodeById["n_hook"].DurationSeconds.Should().Be(30);
    }

    [Fact]
    public void AdjustDuration_Declines_When_No_Shrinkable_Node()
    {
        var m = new AdjustDurationMutator(shrinkFactor: 0.7, minDurationSeconds: 4);
        // Build a graph where every node is already <= floor.
        var nodes = new[]
        {
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup, 4, "calm",  new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Hook,  3, "calm",  new[] { "h" }, NodePayload.Empty),
        };
        var edges = new[] { new NarrativeEdge("a", "b") };
        var graph = new NarrativeGraph(nodes, edges);

        m.CanApply(graph, TensionCollapse()).Should().BeFalse();
        var act = () => m.Apply(graph, TensionCollapse());
        act.Should().Throw<MutationException>();
    }

    [Fact]
    public void AdjustDuration_Rejects_OutOfRange_Constructor_Args()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdjustDurationMutator(shrinkFactor: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdjustDurationMutator(shrinkFactor: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdjustDurationMutator(minDurationSeconds: 0));
    }

    // ───────────────────────────────────────────────────────────────────────
    // ChangeEmotionMutator
    // ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void ChangeEmotion_Rewrites_Calm_Node_With_TensionDelta()
    {
        var m = new ChangeEmotionMutator();
        var graph = HealthyLinear();

        m.CanApply(graph, TensionCollapse()).Should().BeTrue();
        var result = m.Apply(graph, TensionCollapse());

        // First calm node by ordinal id is "n_hook".
        var rewritten = result.MutatedGraph.NodeById["n_hook"];
        rewritten.Emotion.Should().Be(ChangeEmotionMutator.DefaultReplacementEmotion);
        rewritten.Payload.TensionDeltaOverride.Should().Be(ChangeEmotionMutator.InjectedTensionDelta);
        result.AffectedNodeIds.Should().ContainSingle().Which.Should().Be("n_hook");
    }

    [Fact]
    public void ChangeEmotion_Declines_When_No_Calm_Coded_Node_Exists()
    {
        var m = new ChangeEmotionMutator();
        var nodes = new[]
        {
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Conflict, 30, "fear",    new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Peak,     30, "tension", new[] { "h" }, NodePayload.Empty),
        };
        var graph = new NarrativeGraph(nodes, new[] { new NarrativeEdge("a", "b") });

        m.CanApply(graph, TensionCollapse()).Should().BeFalse();
    }

    [Fact]
    public void ChangeEmotion_Rejects_Empty_Replacement()
    {
        Assert.Throws<ArgumentException>(() => new ChangeEmotionMutator("   "));
    }

    // ───────────────────────────────────────────────────────────────────────
    // RerouteEdgeMutator
    // ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void RerouteEdge_Rewrites_Soft_Edge_Into_Calm_Node_To_Bypass_It()
    {
        var m = new RerouteEdgeMutator();
        var graph = DiamondWithFiller();

        m.CanApply(graph, TensionCollapse()).Should().BeTrue();
        var result = m.Apply(graph, TensionCollapse());

        // "n_hook -soft-> n_filler" should become "n_hook -soft-> n_peak".
        result.MutatedGraph.Edges.Should()
            .ContainSingle(e => e.FromNodeId == "n_hook" && e.ToNodeId == "n_peak" && e.Dependency == DependencyKind.Soft)
            .And.NotContain(e => e.FromNodeId == "n_hook" && e.ToNodeId == "n_filler");
        result.AffectedNodeIds.Should().Contain(new[] { "n_filler", "n_hook", "n_peak" });
    }

    [Fact]
    public void RerouteEdge_Declines_When_No_Soft_Edge_Available()
    {
        var m = new RerouteEdgeMutator();
        // HealthyLinear has only Hard edges.
        m.CanApply(HealthyLinear(), TensionCollapse()).Should().BeFalse();
    }

    [Fact]
    public void RerouteEdge_Produced_Graph_Stays_Acyclic()
    {
        var m = new RerouteEdgeMutator();
        var graph = DiamondWithFiller();
        var result = m.Apply(graph, TensionCollapse());

        // The act of constructing NarrativeGraph already ran cycle-detection, so reaching
        // here is proof. We additionally pin the edge count: we replace one, so total stays 4.
        result.MutatedGraph.Edges.Should().HaveCount(graph.Edges.Count);
        result.MutatedGraph.Nodes.Should().HaveCount(graph.Nodes.Count);
    }

    // ───────────────────────────────────────────────────────────────────────
    // DefaultMutationStrategy
    // ───────────────────────────────────────────────────────────────────────

    [Fact]
    public void DefaultStrategy_Picks_InjectConflictNode_For_TensionCollapse()
    {
        var strat = new DefaultMutationStrategy();
        var result = strat.Repair(TensionCollapsedSeed(), TensionCollapse());

        result.MutatorLabel.Should().Be(InjectConflictNodeMutator.LabelConst);
    }

    [Fact]
    public void DefaultStrategy_Falls_Through_When_FirstChoice_Cannot_Apply()
    {
        // Validator label that InjectConflictNode declines — should fall through to AdjustDuration.
        var strat = new DefaultMutationStrategy();
        var result = strat.Repair(HealthyLinear(), new MutationContext("flat-pacing"));

        result.MutatorLabel.Should().Be(AdjustDurationMutator.LabelConst);
    }

    [Fact]
    public void DefaultStrategy_Throws_When_Whole_Chain_Declines()
    {
        // Build a context every default mutator declines: validator label irrelevant +
        // graph with no calm-coded nodes + no setup/hook nodes + no soft edges.
        var nodes = new[]
        {
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Conflict,   2, "fear",    new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Peak,       2, "tension", new[] { "h" }, NodePayload.Empty),
        };
        var graph = new NarrativeGraph(nodes, new[] { new NarrativeEdge("a", "b") });
        var strat = new DefaultMutationStrategy();

        var act = () => strat.Repair(graph, new MutationContext("flat-pacing"));

        act.Should().Throw<MutationException>()
            .Which.ValidatorLabel.Should().Be("flat-pacing");
    }

    [Fact]
    public void DefaultStrategy_Default_Chain_Is_Locked_Order()
    {
        var strat = new DefaultMutationStrategy();
        strat.Chain.Select(m => m.Label).Should().Equal(
            InjectConflictNodeMutator.LabelConst,
            AdjustEnergyForIntentMutator.LabelConst,
            InjectPayoffNodeMutator.LabelConst,
            AdjustDurationMutator.LabelConst,
            ChangeEmotionMutator.LabelConst,
            RerouteEdgeMutator.LabelConst);
    }

    [Fact]
    public void DefaultStrategy_Rejects_Empty_Custom_Chain()
    {
        Assert.Throws<ArgumentException>(() => new DefaultMutationStrategy(Array.Empty<INarrativeMutator>()));
    }

    [Fact]
    public void Mutators_Are_Pure_Same_Input_Same_Output()
    {
        var strat = new DefaultMutationStrategy();
        var r1 = strat.Repair(TensionCollapsedSeed(), TensionCollapse());
        var r2 = strat.Repair(TensionCollapsedSeed(), TensionCollapse());

        r1.MutatorLabel.Should().Be(r2.MutatorLabel);
        r1.AffectedNodeIds.Should().Equal(r2.AffectedNodeIds);
        r1.MutatedGraph.Nodes.Select(n => n.Id).Should().Equal(r2.MutatedGraph.Nodes.Select(n => n.Id));
        r1.MutatedGraph.Edges.Select(e => $"{e.FromNodeId}->{e.ToNodeId}")
            .Should().Equal(r2.MutatedGraph.Edges.Select(e => $"{e.FromNodeId}->{e.ToNodeId}"));
    }
}
