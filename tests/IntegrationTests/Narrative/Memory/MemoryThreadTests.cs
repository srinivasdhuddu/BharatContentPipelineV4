using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;
using Xunit;

namespace IntegrationTests.Narrative.Memory;

/// <summary>BNOS Commit 15 — pins the <see cref="MemoryThread"/> record + analyzer.</summary>
public sealed class MemoryThreadTests
{
    [Fact]
    public void OpenAt_Stamps_Required_Fields_With_Open_Status()
    {
        var t = MemoryThread.OpenAt("gun", "n_setup", 60, window: 600);
        t.Name.Should().Be("gun");
        t.SetupNodeId.Should().Be("n_setup");
        t.SetupTimeSeconds.Should().Be(60);
        t.ExpectedPayoffWindowSeconds.Should().Be(600);
        t.PayoffNodeId.Should().BeNull();
        t.Status.Should().Be(MemoryThreadStatus.Open);
    }

    [Fact]
    public void ResolvedAt_Returns_New_Instance_With_Status_And_Payoff()
    {
        var t = MemoryThread.OpenAt("gun", "n_setup", 0, null);
        var r = t.ResolvedAt("n_payoff");
        r.Status.Should().Be(MemoryThreadStatus.Resolved);
        r.PayoffNodeId.Should().Be("n_payoff");
        // Original is untouched (record immutability).
        t.Status.Should().Be(MemoryThreadStatus.Open);
        t.PayoffNodeId.Should().BeNull();
    }

    [Fact]
    public void Abandoned_Returns_New_Instance_With_Abandoned_Status()
    {
        var t = MemoryThread.OpenAt("gun", "n_setup", 0, null).Abandoned();
        t.Status.Should().Be(MemoryThreadStatus.Abandoned);
    }

    [Theory]
    [InlineData("", "n_setup")]
    [InlineData("   ", "n_setup")]
    [InlineData("gun", "")]
    [InlineData("gun", "   ")]
    public void OpenAt_Rejects_Blank_Identifiers(string name, string setupId)
    {
        var act = () => MemoryThread.OpenAt(name, setupId, 0, null);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ResolvedAt_Rejects_Blank_PayoffNodeId()
    {
        var t = MemoryThread.OpenAt("gun", "n_setup", 0, null);
        ((Func<MemoryThread>)(() => t.ResolvedAt("   "))).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void MemoryThreadKeys_Are_Locked()
    {
        MemoryThreadKeys.Setup.Should().Be("memory.setup");
        MemoryThreadKeys.Payoff.Should().Be("memory.payoff");
        MemoryThreadKeys.WindowSeconds.Should().Be("memory.window");
    }

    // ─── MemoryGraphAnalyzer ───────────────────────────────────────────────

    private static NodePayload Tag(params (string k, string v)[] kv) =>
        new(Tags: kv.ToImmutableDictionary(p => p.k, p => p.v));

    private static NarrativeGraph LinearGraph(params NarrativeNode[] nodes)
    {
        var edges = new List<NarrativeEdge>();
        for (var i = 0; i < nodes.Length - 1; i++)
            edges.Add(new NarrativeEdge(nodes[i].Id, nodes[i + 1].Id));
        return new NarrativeGraph(nodes, edges);
    }

    [Fact]
    public void Analyzer_Returns_Empty_When_No_Tags()
    {
        var g = LinearGraph(
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Hook, 30, "calm", new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));

        MemoryGraphAnalyzer.Derive(g).Should().BeEmpty();
    }

    [Fact]
    public void Analyzer_Resolves_Setup_And_Payoff()
    {
        var g = LinearGraph(
            new NarrativeNode("setup",  NodeType.Linear, NarrativePhase.Setup,      60, "calm",   new[] { "h" }, Tag(("memory.setup", "gun"), ("memory.window", "600"))),
            new NarrativeNode("middle", NodeType.Linear, NarrativePhase.Conflict,   60, "fear",   new[] { "h" }, NodePayload.Empty),
            new NarrativeNode("payoff", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, Tag(("memory.payoff", "gun"))));

        var ledger = MemoryGraphAnalyzer.Derive(g);
        ledger.Should().HaveCount(1);
        ledger[0].Name.Should().Be("gun");
        ledger[0].SetupNodeId.Should().Be("setup");
        ledger[0].PayoffNodeId.Should().Be("payoff");
        ledger[0].SetupTimeSeconds.Should().Be(0);
        ledger[0].ExpectedPayoffWindowSeconds.Should().Be(600);
        ledger[0].Status.Should().Be(MemoryThreadStatus.Resolved);
    }

    [Fact]
    public void Analyzer_Leaves_Unresolved_Setup_Open()
    {
        var g = LinearGraph(
            new NarrativeNode("setup", NodeType.Linear, NarrativePhase.Setup, 60, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("end",   NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));

        var ledger = MemoryGraphAnalyzer.Derive(g);
        ledger.Should().HaveCount(1);
        ledger[0].Status.Should().Be(MemoryThreadStatus.Open);
        ledger[0].PayoffNodeId.Should().BeNull();
        ledger[0].ExpectedPayoffWindowSeconds.Should().BeNull();
    }

    [Fact]
    public void Analyzer_Skips_Bogus_Window_Tag()
    {
        var g = LinearGraph(
            new NarrativeNode("a", NodeType.Linear, NarrativePhase.Setup, 30, "calm", new[] { "h" }, Tag(("memory.setup", "x"), ("memory.window", "not-an-int"))),
            new NarrativeNode("b", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));
        var ledger = MemoryGraphAnalyzer.Derive(g);
        ledger.Should().HaveCount(1);
        ledger[0].ExpectedPayoffWindowSeconds.Should().BeNull();
    }

    [Fact]
    public void Analyzer_Multiple_Threads_Are_Independent()
    {
        var g = LinearGraph(
            new NarrativeNode("s1", NodeType.Linear, NarrativePhase.Setup, 30, "calm", new[] { "h" }, Tag(("memory.setup", "gun"))),
            new NarrativeNode("s2", NodeType.Linear, NarrativePhase.Setup, 30, "calm", new[] { "h" }, Tag(("memory.setup", "key"))),
            new NarrativeNode("p1", NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, Tag(("memory.payoff", "gun"))),
            new NarrativeNode("end",NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, NodePayload.Empty));

        var ledger = MemoryGraphAnalyzer.Derive(g);
        ledger.Should().HaveCount(2);
        ledger.Single(t => t.Name == "gun").Status.Should().Be(MemoryThreadStatus.Resolved);
        ledger.Single(t => t.Name == "key").Status.Should().Be(MemoryThreadStatus.Open);
    }

    [Fact]
    public void Analyzer_Is_Deterministic()
    {
        var g = LinearGraph(
            new NarrativeNode("s",  NodeType.Linear, NarrativePhase.Setup, 30, "calm", new[] { "h" }, Tag(("memory.setup", "gun"), ("memory.window", "120"))),
            new NarrativeNode("p",  NodeType.Linear, NarrativePhase.Resolution, 30, "relief", new[] { "h" }, Tag(("memory.payoff", "gun"))));
        var a = MemoryGraphAnalyzer.Derive(g);
        var b = MemoryGraphAnalyzer.Derive(g);
        a.Should().BeEquivalentTo(b);
    }
}
