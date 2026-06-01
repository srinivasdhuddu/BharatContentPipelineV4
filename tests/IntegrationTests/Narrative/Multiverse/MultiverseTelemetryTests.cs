using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Post-G5 — pins <see cref="MultiverseTelemetry"/> snapshot semantics.</summary>
[Collection(nameof(MultiverseTelemetryTestCollection))]
public sealed class MultiverseTelemetryTests
{
    public MultiverseTelemetryTests() => MultiverseTelemetry.ResetForTests();

    [Fact]
    public void Empty_State_Yields_Zero_Snapshot()
    {
        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(0);
        snap.VariantsGenerated.Should().Be(0);
        snap.FrontierTotal.Should().Be(0);
        snap.DroppedDominated.Should().Be(0);
        snap.AverageWinnerWeightedScore.Should().Be(0.0);
        snap.WinsByMutator.Should().BeEmpty();
    }

    [Fact]
    public void Single_Record_Updates_All_Counters()
    {
        MultiverseTelemetry.Record(variantsGenerated: 5, frontierSize: 2, winnerMutatorLabel: "inject_conflict", winnerWeightedScore: 0.72);

        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(1);
        snap.VariantsGenerated.Should().Be(5);
        snap.FrontierTotal.Should().Be(2);
        snap.DroppedDominated.Should().Be(3);
        snap.AverageWinnerWeightedScore.Should().BeApproximately(0.72, 1e-9);
        snap.WinsByMutator.Should().ContainKey("inject_conflict").WhoseValue.Should().Be(1);
    }

    [Fact]
    public void Multiple_Records_Aggregate_Average_And_Wins()
    {
        MultiverseTelemetry.Record(3, 2, "a", 0.4);
        MultiverseTelemetry.Record(4, 3, "b", 0.6);
        MultiverseTelemetry.Record(5, 1, "a", 0.8);

        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(3);
        snap.VariantsGenerated.Should().Be(12);
        snap.FrontierTotal.Should().Be(6);
        snap.DroppedDominated.Should().Be(6);
        snap.AverageWinnerWeightedScore.Should().BeApproximately(0.6, 1e-9); // (0.4+0.6+0.8)/3
        snap.WinsByMutator["a"].Should().Be(2);
        snap.WinsByMutator["b"].Should().Be(1);
    }

    [Fact]
    public void Snapshot_Is_Defensive_Copy()
    {
        MultiverseTelemetry.Record(2, 1, "x", 0.5);
        var snap = MultiverseTelemetry.Snapshot();

        // Mutating live state must not change the prior snapshot.
        MultiverseTelemetry.Record(2, 1, "x", 0.5);
        snap.Invocations.Should().Be(1);
        snap.WinsByMutator["x"].Should().Be(1);
    }

    [Fact]
    public void Reset_Clears_All_State()
    {
        MultiverseTelemetry.Record(2, 1, "x", 0.5);
        MultiverseTelemetry.ResetForTests();
        var snap = MultiverseTelemetry.Snapshot();
        snap.Invocations.Should().Be(0);
        snap.WinsByMutator.Should().BeEmpty();
    }
}

[CollectionDefinition(nameof(MultiverseTelemetryTestCollection), DisableParallelization = true)]
public sealed class MultiverseTelemetryTestCollection { }
