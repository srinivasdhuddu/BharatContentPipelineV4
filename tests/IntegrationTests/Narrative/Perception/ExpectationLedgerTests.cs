using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Perception;
using Xunit;

namespace IntegrationTests.Narrative.Perception;

/// <summary>BNOS Phase I §2 — pins the running expectation ledger.</summary>
public sealed class ExpectationLedgerTests
{
    [Fact]
    public void Empty_Has_Zero_Counts_And_Setup_Mode()
    {
        ExpectationLedger.Empty.ObservedCount.Should().Be(0);
        ExpectationLedger.Empty.ChargedCount.Should().Be(0);
        ExpectationLedger.Empty.ChargedRatio.Should().Be(0d);
        ExpectationLedger.Empty.ModePhase.Should().Be(NarrativePhase.Setup);
    }

    [Fact]
    public void Observe_Updates_Counts_And_Ratios_Immutably()
    {
        var l1 = ExpectationLedger.Empty.Observe(NarrativePhase.Hook, charged: true);
        var l2 = l1.Observe(NarrativePhase.Conflict, charged: true);
        var l3 = l2.Observe(NarrativePhase.Setup,    charged: false);

        l3.ObservedCount.Should().Be(3);
        l3.ChargedCount.Should().Be(2);
        l3.ChargedRatio.Should().BeApproximately(2d / 3d, 1e-9);
        ExpectationLedger.Empty.ObservedCount.Should().Be(0); // immutable
    }

    [Fact]
    public void ModePhase_Is_Most_Frequent_Phase()
    {
        var l = ExpectationLedger.Empty
            .Observe(NarrativePhase.Hook,     true)
            .Observe(NarrativePhase.Conflict, true)
            .Observe(NarrativePhase.Conflict, false)
            .Observe(NarrativePhase.Setup,    false);

        l.ModePhase.Should().Be(NarrativePhase.Conflict);
    }

    [Fact]
    public void ModePhase_Ties_Broken_In_Phase_Declaration_Order()
    {
        var l = ExpectationLedger.Empty
            .Observe(NarrativePhase.Conflict, true)
            .Observe(NarrativePhase.Hook,     true);

        // Hook (0) < Conflict (3); declaration-order tie-break picks Hook.
        l.ModePhase.Should().Be(NarrativePhase.Hook);
    }
}
