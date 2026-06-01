using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Post-G5 — pins <see cref="FrontierReplay"/>.</summary>
public sealed class FrontierReplayTests
{
    private static NarrativeGraph EmptyGraph() => new(System.Array.Empty<NarrativeNode>(), System.Array.Empty<NarrativeEdge>());
    private static GraphVariant V(string label) => new(EmptyGraph(), label, $"d-{label}");

    private static string EncodeFor(string winnerLabel, string? siblingLabel = null, string? droppedLabel = null)
    {
        var scored = new List<(GraphVariant, MultiObjectiveScore)>
        {
            (V(winnerLabel), MultiObjectiveScore.Create(0.8, 0.6, 0.6, 0.6, 0.6)),
        };
        if (siblingLabel is not null)
            scored.Add((V(siblingLabel), MultiObjectiveScore.Create(0.5, 0.9, 0.6, 0.6, 0.6)));
        if (droppedLabel is not null)
            scored.Add((V(droppedLabel), MultiObjectiveScore.Create(0.2, 0.2, 0.2, 0.2, 0.2)));

        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;
        return FrontierAuditPayload.Encode(scored, sel, $"diag-{winnerLabel}");
    }

    [Fact]
    public void Replay_Empty_Returns_Zeroes()
    {
        var s = FrontierReplay.Replay(System.Array.Empty<(int, string?)>());
        s.TotalRows.Should().Be(0);
        s.ParsedRows.Should().Be(0);
        s.SkippedRows.Should().Be(0);
        s.Timeline.Should().BeEmpty();
        s.WinsByMutator.Should().BeEmpty();
    }

    [Fact]
    public void Replay_Skips_Rows_Without_Versioned_Prefix()
    {
        var rows = new List<(int, string?)>
        {
            (1, "phash drop at 14s"),       // legacy (DefaultLoop)
            (2, null),                       // null
            (3, EncodeFor("inject_conflict", droppedLabel: "adjust_duration")),
        };
        var s = FrontierReplay.Replay(rows);
        s.TotalRows.Should().Be(3);
        s.ParsedRows.Should().Be(1);
        s.SkippedRows.Should().Be(2);
        s.Timeline.Should().ContainSingle().Which.Winner.Should().Be("inject_conflict");
    }

    [Fact]
    public void Replay_Orders_By_Iteration_And_Aggregates()
    {
        var rows = new List<(int, string?)>
        {
            (3, EncodeFor("change_emotion", siblingLabel: "inject_conflict", droppedLabel: "adjust_duration")),
            (1, EncodeFor("inject_conflict", droppedLabel: "adjust_duration")),
            (2, EncodeFor("inject_conflict", siblingLabel: "change_emotion")),
        };

        var s = FrontierReplay.Replay(rows);

        s.ParsedRows.Should().Be(3);
        s.Timeline.Select(e => e.IterationNumber).Should().ContainInOrder(1, 2, 3);
        s.WinsByMutator["inject_conflict"].Should().Be(2);
        s.WinsByMutator["change_emotion"].Should().Be(1);
        s.AverageFrontierSize.Should().BeGreaterThan(0);
        s.AverageWeighted.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Replay_Preserves_Frontier_And_Dropped_Labels_Per_Row()
    {
        var rows = new List<(int, string?)>
        {
            (1, EncodeFor("inject_conflict", siblingLabel: "change_emotion", droppedLabel: "adjust_duration")),
        };
        var s = FrontierReplay.Replay(rows);
        var entry = s.Timeline.Single();
        entry.FrontierLabels.Should().BeEquivalentTo(new[] { "inject_conflict", "change_emotion" });
        entry.DroppedLabels.Should().ContainSingle().Which.Should().Be("adjust_duration");
        entry.HumanDescription.Should().Be("diag-inject_conflict");
    }
}
