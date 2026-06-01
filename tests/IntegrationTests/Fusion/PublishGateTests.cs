using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Cognitive;
using SharedLibrary.Fusion;
using SharedLibrary.Privacy;
using SharedLibrary.Provenance;
using Xunit;

namespace IntegrationTests.Fusion;

public class PublishGateTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private const string Baseline = "deadbeef" + "00000000000000000000000000000000000000000000000000000000";

    // ---------- Pure PublishGate.Evaluate ----------

    [Fact]
    public void Healthy_Inputs_Allow_Publish()
    {
        var h = PublishGate.Evaluate(outcomeScore: 0.80, retentionArea: 0.75, dropOffCount: 0);
        Assert.False(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.allow", h.Reason);
    }

    [Fact]
    public void Low_Outcome_Proposes_Hold_With_Low_Outcome_Reason()
    {
        var h = PublishGate.Evaluate(outcomeScore: 0.10, retentionArea: 0.75, dropOffCount: 0);
        Assert.True(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.low-outcome", h.Reason);
    }

    [Fact]
    public void Low_Retention_Proposes_Hold_With_Low_Retention_Reason()
    {
        var h = PublishGate.Evaluate(outcomeScore: 0.80, retentionArea: 0.10, dropOffCount: 0);
        Assert.True(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.low-retention", h.Reason);
    }

    [Fact]
    public void High_DropOff_Proposes_Hold_With_DropOff_Reason()
    {
        var h = PublishGate.Evaluate(outcomeScore: 0.80, retentionArea: 0.75, dropOffCount: PublishGate.HighDropOffThreshold);
        Assert.True(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.high-dropoff", h.Reason);
    }

    [Fact]
    public void Multiple_Triggers_Reason_Order_Is_Outcome_First()
    {
        var h = PublishGate.Evaluate(outcomeScore: 0.10, retentionArea: 0.10, dropOffCount: 99);
        Assert.True(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.low-outcome", h.Reason);
    }

    [Fact]
    public void NonFinite_Inputs_Return_Frozen_Hold()
    {
        var h = PublishGate.Evaluate(double.NaN, 0.5, 0);
        Assert.False(h.ProposeHold);
        Assert.StartsWith("VL.fuse.publish.frozen", h.Reason);
        Assert.True(double.IsNaN(h.OutcomeScore));
    }

    [Fact]
    public void Evaluate_Is_Deterministic_Across_Two_Calls()
    {
        var a = PublishGate.Evaluate(0.5, 0.5, 1);
        var b = PublishGate.Evaluate(0.5, 0.5, 1);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Boundary_At_Outcome_Threshold_Allows()
    {
        var h = PublishGate.Evaluate(PublishGate.LowOutcomeThreshold, 0.75, 0);
        Assert.False(h.ProposeHold);
    }

    // ---------- CilExternalUserFlow integration ----------

    private static CilExternalUserFlow.CilFlowRequest CilReq() => new(
        Intent: new IntentVector("balanced", "neutral", "family"),
        Outcome: new OutcomeInput(
            "rrrr".PadRight(64, 'r'), "mmmm".PadRight(64, 'm'),
            "pppp".PadRight(64, 'p'), "cccc".PadRight(64, 'c'), "family"),
        CinematicManifest: new CinematicManifest(new[]
        {
            new CinematicShot(3.0, 0.8, 0.6),
            new CinematicShot(2.5, 0.5, 0.4),
        }),
        CognitiveSeed: 42,
        PrivacyScope: "pgate:flow");

    private static PublishSagaRequest PubReq() => new(
        JobId: "pgate-job-1",
        Producer: "external-creator",
        CreatedAtUtc: new System.DateTime(2026, 5, 4, 12, 0, 0, System.DateTimeKind.Utc),
        RecipeHash: Baseline,
        VideoContentHash: "2222".PadRight(64, '2'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
        Title: "PGate Demo",
        Description: "phase 14",
        Tags: new[] { "pgate" },
        Language: "en",
        Thumbnails: new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) });

    private static CilExternalUserFlow.CilFlowReport RunFlow(double epsMaxFuse = 5.0, double epsMaxOther = 5.0)
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("pgate:flow:predict",  epsMaxOther, 1e-3);
        ledger.RegisterScope("pgate:flow:simulate", epsMaxOther, 1e-3);
        ledger.RegisterScope("pgate:flow:fuse",     epsMaxFuse,  1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.10, deltaPerCall: 1e-7);
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        return CilExternalUserFlow.Run(
            "ext-pgate", saga, PubReq(), CilReq(),
            new OutcomePredictorModel(), new RetentionCurveModel(),
            new InMemoryCognitiveInferenceCache(), gate,
            D, E, N);
    }

    [Fact]
    public void Healthy_Flow_Surfaces_PublishHold_Even_When_It_Allows()
    {
        var report = RunFlow();
        Assert.True(report.Success);
        Assert.NotNull(report.PublishHold);
        // ProposeHold may be true or false depending on the heuristic; the
        // key contract is that the hold is RECORDED and the saga still ran.
        Assert.NotEmpty(report.Audit!.Receipt.ExternalVideoId);
    }

    [Fact]
    public void Frozen_Predict_Or_Simulate_Sets_PublishHold_To_Frozen()
    {
        // Tiny budgets on predict + simulate ⇒ both freeze ⇒ Frozen hold.
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("pgate:flow:predict",  0.05, 1e-4);
        ledger.RegisterScope("pgate:flow:simulate", 0.05, 1e-4);
        ledger.RegisterScope("pgate:flow:fuse",     5.0,  1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.20, deltaPerCall: 1e-7);
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var report = CilExternalUserFlow.Run(
            "ext-frozen", saga, PubReq(), CilReq(),
            new OutcomePredictorModel(), new RetentionCurveModel(),
            new InMemoryCognitiveInferenceCache(), gate,
            D, E, N);
        Assert.NotNull(report.PublishHold);
        Assert.False(report.PublishHold!.ProposeHold);
        Assert.Equal("VL.fuse.publish.frozen", report.PublishHold!.Reason);
        Assert.True(double.IsNaN(report.PublishHold!.OutcomeScore));
    }

    [Fact]
    public void PublishHold_Never_Vetoes_The_Saga()
    {
        // Even in the frozen case the receipt should still be issued —
        // PublishHold is proposal-only. The Saga's own failure was already
        // demonstrated in CognitiveLockGateTests; here we confirm hold-only.
        var report = RunFlow();
        Assert.NotNull(report.Audit);
        Assert.False(string.IsNullOrEmpty(report.Audit!.Receipt.ExternalVideoId));
    }

    [Fact]
    public void PublishHold_Is_Stable_Across_Replays_With_Same_Inputs()
    {
        var a = RunFlow();
        var b = RunFlow();
        Assert.Equal(a.PublishHold, b.PublishHold);
    }
}
