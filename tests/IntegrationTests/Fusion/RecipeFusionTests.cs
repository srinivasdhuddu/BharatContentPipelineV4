using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Cognitive;
using SharedLibrary.Fusion;
using SharedLibrary.Privacy;
using SharedLibrary.Provenance;
using Xunit;

namespace IntegrationTests.Fusion;

public class RecipeFusionTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private const string Baseline = "deadbeef" + "00000000000000000000000000000000000000000000000000000000";

    // ---------- IntentDelta ----------

    [Fact]
    public void IntentDelta_Validated_Clamps_To_Bounds()
    {
        var d = new IntentDelta(2.0, -3.0, 5.0).Validated();
        Assert.Equal( IntentDelta.MaxAbsDelta, d.PaceDelta);
        Assert.Equal(-IntentDelta.MaxAbsDelta, d.ToneDelta);
        Assert.Equal( IntentDelta.MaxAbsDelta, d.EnergyDelta);
    }

    [Fact]
    public void IntentDelta_Validated_Drops_NonFinite_To_Zero()
    {
        var d = new IntentDelta(double.NaN, double.PositiveInfinity, double.NegativeInfinity).Validated();
        Assert.Equal(0.0, d.PaceDelta);
        Assert.Equal(0.0, d.ToneDelta);
        Assert.Equal(0.0, d.EnergyDelta);
    }

    [Fact]
    public void IntentDelta_Identity_Is_All_Zero_And_Detected()
    {
        Assert.True(IntentDelta.Identity.IsIdentity);
        Assert.False(new IntentDelta(0.1, 0, 0).IsIdentity);
    }

    [Fact]
    public void IntentDelta_FromIntentShift_Stays_Within_Bounds()
    {
        var a = new IntentVector("slow",    "warm",   "learner");
        var b = new IntentVector("fast",    "urgent", "fan");
        var d = IntentDelta.FromIntentShift(a, b);
        Assert.True(System.Math.Abs(d.PaceDelta)   <= IntentDelta.MaxAbsDelta);
        Assert.True(System.Math.Abs(d.ToneDelta)   <= IntentDelta.MaxAbsDelta);
        Assert.True(System.Math.Abs(d.EnergyDelta) <= IntentDelta.MaxAbsDelta);
        Assert.True(d.PaceDelta   > 0);  // slow -> fast
        Assert.True(d.ToneDelta   > 0);  // warm -> urgent
        Assert.True(d.EnergyDelta > 0);  // learner -> fan
    }

    // ---------- RecipeFusion ----------

    [Fact]
    public void Apply_With_Null_Proposals_Is_Identity()
    {
        var fused = RecipeFusion.Apply(Baseline, null, null);
        Assert.Equal(Baseline, fused.FusedRecipeHash);
        Assert.Empty(fused.Trace);
        Assert.True(fused.IsIdentity);
    }

    [Fact]
    public void Apply_With_Identity_Delta_And_Hold_Action_Is_Identity()
    {
        var fused = RecipeFusion.Apply(Baseline, IntentDelta.Identity, AdaptiveAction.Hold);
        Assert.Equal(Baseline, fused.FusedRecipeHash);
        Assert.Empty(fused.Trace);
        Assert.True(fused.IsIdentity);
    }

    [Fact]
    public void Apply_With_Real_Nudge_Changes_Hash_And_Records_Trace()
    {
        var fused = RecipeFusion.Apply(Baseline, new IntentDelta(0.1, -0.05, 0.2), null);
        Assert.NotEqual(Baseline, fused.FusedRecipeHash);
        Assert.False(fused.IsIdentity);
        Assert.Equal(3, fused.Trace.Count);
        Assert.All(fused.Trace, t => Assert.StartsWith("VL.fuse.recipe.", t.Axis));
    }

    [Fact]
    public void Apply_Is_Deterministic_Across_Two_Calls()
    {
        var d = new IntentDelta(0.1, 0.0, -0.2);
        var f1 = RecipeFusion.Apply(Baseline, d, AdaptiveAction.Shorten);
        var f2 = RecipeFusion.Apply(Baseline, d, AdaptiveAction.Shorten);
        Assert.Equal(f1.FusedRecipeHash, f2.FusedRecipeHash);
        Assert.Equal(f1.Trace.Count, f2.Trace.Count);
    }

    [Fact]
    public void Apply_Clamps_Out_Of_Range_Before_Hashing()
    {
        var clamped = new IntentDelta( IntentDelta.MaxAbsDelta, 0, 0);
        var huge    = new IntentDelta(99.0,                     0, 0);
        Assert.Equal(
            RecipeFusion.Apply(Baseline, clamped, null).FusedRecipeHash,
            RecipeFusion.Apply(Baseline, huge,    null).FusedRecipeHash);
    }

    [Fact]
    public void Apply_Different_Action_Yields_Different_Hash()
    {
        var d = new IntentDelta(0.1, 0, 0);
        Assert.NotEqual(
            RecipeFusion.Apply(Baseline, d, AdaptiveAction.Shorten).FusedRecipeHash,
            RecipeFusion.Apply(Baseline, d, AdaptiveAction.Lengthen).FusedRecipeHash);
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
        PrivacyScope: "fuse:flow");

    private static PublishSagaRequest PubReq() => new(
        JobId: "fuse-job-1",
        Producer: "external-creator",
        CreatedAtUtc: new System.DateTime(2026, 5, 4, 12, 0, 0, System.DateTimeKind.Utc),
        RecipeHash: Baseline,
        VideoContentHash: "2222".PadRight(64, '2'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
        Title: "Fuse Demo",
        Description: "phase 13",
        Tags: new[] { "fuse" },
        Language: "en",
        Thumbnails: new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) });

    private static CilExternalUserFlow.CilFlowReport RunFlow(
        IntentDelta? delta, AdaptiveAction? action, double epsMax = 5.0)
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("fuse:flow:predict",  epsMax, 1e-3);
        ledger.RegisterScope("fuse:flow:simulate", epsMax, 1e-3);
        ledger.RegisterScope("fuse:flow:fuse",     epsMax, 1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.10, deltaPerCall: 1e-7);
        var saga = new PublishSaga(new FakeYouTubePublishSink());
        return CilExternalUserFlow.Run(
            "ext-fuse", saga, PubReq(), CilReq(),
            new OutcomePredictorModel(), new RetentionCurveModel(),
            new InMemoryCognitiveInferenceCache(), gate,
            D, E, N, delta, action);
    }

    [Fact]
    public void Flow_Without_Proposals_Preserves_Baseline_Recipe_In_Provenance()
    {
        var report = RunFlow(null, null);
        Assert.True(report.Success);
        Assert.Null(report.FusedRecipe);
        Assert.Equal(Baseline, report.Audit!.Provenance.RecipeHashBlake2b);
    }

    [Fact]
    public void Flow_With_Real_Nudge_Replaces_Recipe_Hash_In_Provenance()
    {
        var report = RunFlow(new IntentDelta(0.1, 0, -0.05), null);
        Assert.True(report.Success);
        Assert.NotNull(report.FusedRecipe);
        Assert.False(report.FusedRecipe!.IsIdentity);
        Assert.NotEqual(Baseline, report.Audit!.Provenance.RecipeHashBlake2b);
        Assert.Equal(report.FusedRecipe!.FusedRecipeHash, report.Audit!.Provenance.RecipeHashBlake2b);
        // recipe-build step reason carries fusion marker.
        var rb = report.Results.First(r => r.Step == "recipe-build");
        Assert.Contains("fuse=", rb.Reason);
    }

    [Fact]
    public void Flow_With_Proposal_But_Frozen_Fuse_Scope_Falls_Back_To_Baseline()
    {
        // Tiny budget on the fuse scope -> first charge denies fusion;
        // predict + simulate budgets remain healthy so the flow still ships.
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("fuse:flow:predict",  5.0,  1e-3);
        ledger.RegisterScope("fuse:flow:simulate", 5.0,  1e-3);
        ledger.RegisterScope("fuse:flow:fuse",     0.05, 1e-4);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.20, deltaPerCall: 1e-7);

        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var report = CilExternalUserFlow.Run(
            "ext-fuse-frozen", saga, PubReq(), CilReq(),
            new OutcomePredictorModel(), new RetentionCurveModel(),
            new InMemoryCognitiveInferenceCache(), gate,
            D, E, N,
            proposedDelta: new IntentDelta(0.1, 0, 0),
            proposedAction: AdaptiveAction.Shorten);

        Assert.True(report.Success); // proposal-only — frozen fuse must NOT fail the flow.
        Assert.Equal(Baseline, report.Audit!.Provenance.RecipeHashBlake2b);
        Assert.NotNull(report.FusedRecipe);
        Assert.True(report.FusedRecipe!.IsIdentity);
    }
}
