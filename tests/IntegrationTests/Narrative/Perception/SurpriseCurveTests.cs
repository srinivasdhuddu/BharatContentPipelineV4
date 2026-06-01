using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Perception;
using Xunit;

namespace IntegrationTests.Narrative.Perception;

/// <summary>BNOS Phase I §2 — pins per-prediction surprise scoring.</summary>
public sealed class SurpriseCurveTests
{
    private static NarrativeNode N(int id, NarrativePhase phase, string emotion, params string[] chars) =>
        new($"n_{id}", NodeType.Linear, phase, 60, emotion,
            chars.Length == 0 ? new[] { "h1" } : chars,
            NodePayload.Empty);

    [Fact]
    public void Empty_Ledger_Builds_Empty_Curve_With_Mean_Zero()
    {
        var nodes = new[] { N(0, NarrativePhase.Hook, "fear") };
        var curve = SurpriseCurve.Build(PredictionLedger.Empty, nodes);
        curve.Should().BeEmpty();
        SurpriseCurve.Mean(curve).Should().Be(0d);
    }

    [Fact]
    public void Correct_Prediction_Scores_Zero()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Hook,  "fear"),
            N(1, NarrativePhase.Setup, "calm"),
        };
        var ledger = PredictionLedger.Empty.Append(
            new PredictionEntry(AtIndex: 0, ForIndex: 1,
                ExpectedPhase: NarrativePhase.Setup, ExpectedCharged: false));

        var curve = SurpriseCurve.Build(ledger, nodes);
        curve.Should().ContainSingle().Which.Should().Be(0d);
    }

    [Fact]
    public void Wrong_Phase_Only_Scores_PhaseMissWeight()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Hook,    "fear"),
            N(1, NarrativePhase.Setup,   "calm"),
        };
        var ledger = PredictionLedger.Empty.Append(
            new PredictionEntry(0, 1, NarrativePhase.Conflict, false));
        var curve = SurpriseCurve.Build(ledger, nodes);
        curve[0].Should().BeApproximately(SurpriseCurve.PhaseMissWeight, 1e-9);
    }

    [Fact]
    public void Wrong_Charge_Only_Scores_ChargeMissWeight()
    {
        var nodes = new[]
        {
            N(0, NarrativePhase.Hook,  "fear"),
            N(1, NarrativePhase.Setup, "calm"),
        };
        var ledger = PredictionLedger.Empty.Append(
            new PredictionEntry(0, 1, NarrativePhase.Setup, ExpectedCharged: true));
        var curve = SurpriseCurve.Build(ledger, nodes);
        curve[0].Should().BeApproximately(SurpriseCurve.ChargeMissWeight, 1e-9);
    }

    [Fact]
    public void Out_Of_Range_Prediction_Scores_Max()
    {
        var nodes = new[] { N(0, NarrativePhase.Hook, "fear") };
        var ledger = PredictionLedger.Empty.Append(
            new PredictionEntry(0, ForIndex: 99, NarrativePhase.Setup, false));
        var curve = SurpriseCurve.Build(ledger, nodes);
        curve[0].Should().BeApproximately(SurpriseCurve.Max, 1e-9);
    }
}
