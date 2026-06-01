using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Seeds;
using SharedLibrary.Narrative.Vm;
using Xunit;

namespace IntegrationTests.Narrative;

public sealed class NarrativeSchedulerTests
{
    private readonly TopologicalNarrativeScheduler _scheduler = new();

    [Fact]
    public void Schedule_LinearChain_ProducesOneSlotPerNode()
    {
        var graph = FishermanStormSeed.Build();
        var slots = _scheduler.Schedule(graph);

        slots.Should().HaveCount(graph.Nodes.Count);
        foreach (var s in slots)
            s.NodeIds.Should().HaveCount(1);
    }

    [Fact]
    public void Schedule_LinearChain_StartTimesAreCumulative()
    {
        var graph = FishermanStormSeed.Build();
        var slots = _scheduler.Schedule(graph);

        var t = 0;
        foreach (var s in slots)
        {
            s.StartTimeSeconds.Should().Be(t);
            t += s.DurationSeconds;
        }
        t.Should().Be(1800);
    }

    [Fact]
    public void Schedule_TwoIndependentParallelNodes_GroupsIntoOneSlot()
    {
        var root = NarrativeNode.Sequential("root", NarrativePhase.Setup, 60, "calm");
        var p1 = new NarrativeNode("p1", NodeType.Parallel, NarrativePhase.Conflict, 80, "fear",
            new[] { "char1" }, NodePayload.Empty);
        var p2 = new NarrativeNode("p2", NodeType.Parallel, NarrativePhase.Conflict, 100, "fear",
            new[] { "char2" }, NodePayload.Empty);
        var sync = new NarrativeNode("sync", NodeType.SyncPoint, NarrativePhase.Peak, 60, "climax",
            new[] { "char1", "char2" }, NodePayload.Empty);

        var graph = new NarrativeGraph(
            new[] { root, p1, p2, sync },
            new[]
            {
                new NarrativeEdge(root.Id, p1.Id),
                new NarrativeEdge(root.Id, p2.Id),
                new NarrativeEdge(p1.Id, sync.Id),
                new NarrativeEdge(p2.Id, sync.Id),
            });

        var slots = _scheduler.Schedule(graph);

        // root, [p1+p2], sync — 3 slots.
        slots.Should().HaveCount(3);

        var parallelSlot = slots[1];
        parallelSlot.NodeIds.Should().BeEquivalentTo(new[] { "p1", "p2" });
        parallelSlot.DurationSeconds.Should().Be(100,
            because: "parallel slot duration is the max of its members");
    }

    [Fact]
    public void Schedule_SyncPoint_StartsAfterAllPredecessorsComplete()
    {
        var root = NarrativeNode.Sequential("root", NarrativePhase.Setup, 60, "calm");
        var p1 = new NarrativeNode("p1", NodeType.Parallel, NarrativePhase.Conflict, 80, "fear",
            new[] { "char1" }, NodePayload.Empty);
        var p2 = new NarrativeNode("p2", NodeType.Parallel, NarrativePhase.Conflict, 100, "fear",
            new[] { "char2" }, NodePayload.Empty);
        var sync = new NarrativeNode("sync", NodeType.SyncPoint, NarrativePhase.Peak, 60, "climax",
            new[] { "char1", "char2" }, NodePayload.Empty);

        var graph = new NarrativeGraph(
            new[] { root, p1, p2, sync },
            new[]
            {
                new NarrativeEdge(root.Id, p1.Id),
                new NarrativeEdge(root.Id, p2.Id),
                new NarrativeEdge(p1.Id, sync.Id),
                new NarrativeEdge(p2.Id, sync.Id),
            });

        var slots = _scheduler.Schedule(graph);
        var syncSlot = slots.Single(s => s.NodeIds.Contains("sync"));
        syncSlot.StartTimeSeconds.Should().Be(60 + 100,
            because: "sync waits for the longest parallel branch (p2: 60+100=160)");
    }

    // P-CLEAN S6: Schedule_BhagavadGita_… test moved with BhagavadGitaSeed to
    // DustForTheCinemaOS/CharacterBranches/. The Schedule_IsDeterministic…
    // coverage below remains as the non-POC scheduler verification.

    [Fact]
    public void Schedule_IsDeterministic_AcrossRepeatedCalls()
    {
        var graph = FishermanStormSeed.Build();
        var s1 = _scheduler.Schedule(graph);
        var s2 = _scheduler.Schedule(graph);
        s1.Should().BeEquivalentTo(s2, o => o.WithStrictOrdering());
    }
}
