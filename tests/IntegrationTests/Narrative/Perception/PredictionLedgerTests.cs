using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Perception;
using Xunit;

namespace IntegrationTests.Narrative.Perception;

/// <summary>BNOS Phase I §2 — pins the immutable prediction ledger.</summary>
public sealed class PredictionLedgerTests
{
    [Fact]
    public void Empty_Ledger_Has_Zero_Entries()
    {
        PredictionLedger.Empty.Count.Should().Be(0);
        PredictionLedger.Empty.Entries.Should().BeEmpty();
    }

    [Fact]
    public void Append_Returns_New_Instance_With_Entry()
    {
        var entry = new PredictionEntry(0, 1, SharedLibrary.Narrative.Graph.NarrativePhase.Hook, true);
        var ledger = PredictionLedger.Empty.Append(entry);

        ledger.Count.Should().Be(1);
        ledger.Entries.Single().Should().Be(entry);
        PredictionLedger.Empty.Count.Should().Be(0); // immutability
    }

    [Fact]
    public void Append_Preserves_Order()
    {
        var a = new PredictionEntry(0, 1, SharedLibrary.Narrative.Graph.NarrativePhase.Hook, true);
        var b = new PredictionEntry(1, 2, SharedLibrary.Narrative.Graph.NarrativePhase.Setup, false);
        var c = new PredictionEntry(2, 3, SharedLibrary.Narrative.Graph.NarrativePhase.Conflict, true);

        var ledger = PredictionLedger.Empty.Append(a).Append(b).Append(c);
        ledger.Entries.Should().ContainInOrder(a, b, c);
    }
}
