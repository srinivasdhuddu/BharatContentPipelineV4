using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Cognitive;
using SharedLibrary.Privacy;
using SharedLibrary.Provenance;
using Xunit;

namespace IntegrationTests;

// LEVEL3 Phase 16 fallout — the cil.digest:<short> key is gated behind
// CognitiveBinding.LegacyShortDigest. Phase 15 added an integration test
// that flips the toggle off; this class observes the toggle, so both
// classes must run serially to avoid a parallel-toggle race.
[Collection("LegacyShortDigestSerial")]
public class CilGateAndBundleTests
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;

    [Fact]
    public void LedgerGate_Charges_And_Eventually_Freezes()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("cil:test", epsilonMax: 0.5, deltaMax: 1e-4);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.20, deltaPerCall: 1e-7);

        // First two calls within budget.
        Assert.True(gate.Allow("cil:test", out var r1));
        Assert.Contains("allow", r1);
        Assert.True(gate.Allow("cil:test", out var r2));

        // Eventually the composition pushes us past eps_max=0.5.
        bool froze = false;
        for (int i = 0; i < 40 && !froze; i++)
        {
            if (!gate.Allow("cil:test", out var rN))
            {
                Assert.Contains("frozen", rN);
                froze = true;
            }
        }
        Assert.True(froze, "ledger should freeze before 40 charges at 0.20 per call");
        // Next call is still denied (sticky freeze).
        Assert.False(gate.Allow("cil:test", out _));
    }

    [Fact]
    public void Frozen_Scope_Returns_Frozen_Prediction_With_Empty_Digest()
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("cil:tiny", epsilonMax: 0.05, deltaMax: 1e-4);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.20, deltaPerCall: 1e-7);

        var model = new OutcomePredictorModel();
        var input = new OutcomeInput(
            "rrrr".PadRight(64, 'r'), "mmmm".PadRight(64, 'm'),
            "pppp".PadRight(64, 'p'), "cccc".PadRight(64, 'c'), "family");

        var p = CILBus.Predict(model, input, seed: 1,
            cache: new InMemoryCognitiveInferenceCache(),
            privacyGate: gate, privacyScope: "cil:tiny");

        Assert.Equal("", p.CognitiveDigest);
        Assert.True(double.IsNaN(p.Top.Score));
        Assert.Contains("frozen", p.Reason);
    }

    [Fact]
    public void Unknown_Scope_Denies_Cleanly_Without_Throw()
    {
        var ledger = new PrivacyBudgetLedger();
        var gate = new LedgerPrivacyGate(ledger);
        Assert.False(gate.Allow("nope", out var r));
        Assert.Contains("deny", r);
    }

    [Fact]
    public void Bundle_Hash_Stable_For_Same_Inputs()
    {
        var b = new CognitiveBundle("o", "i", "a", "x");
        Assert.Equal(CognitiveBundleHasher.Hash(b), CognitiveBundleHasher.Hash(b));
    }

    [Fact]
    public void Bundle_Hash_Changes_If_Any_Axis_Tampered()
    {
        var baseB = new CognitiveBundle("o", "i", "a", "x");
        var hash = CognitiveBundleHasher.Hash(baseB);
        Assert.NotEqual(hash, CognitiveBundleHasher.Hash(baseB with { OutcomeDigest = "o2" }));
        Assert.NotEqual(hash, CognitiveBundleHasher.Hash(baseB with { IntentDigest = "i2" }));
        Assert.NotEqual(hash, CognitiveBundleHasher.Hash(baseB with { AdaptiveDigest = "a2" }));
        Assert.NotEqual(hash, CognitiveBundleHasher.Hash(baseB with { ExperienceDigest = "x2" }));
    }

    [Fact]
    public void Bundle_Short_Hash_Has_Twelve_Chars()
    {
        Assert.Equal(12, CognitiveBundleHasher.ShortHash(CognitiveBundle.Empty).Length);
    }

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
        PrivacyScope: "cil:flow");

    private static PublishSagaRequest PubReq() => new(
        JobId: "cil-job-1",
        Producer: "external-creator",
        CreatedAtUtc: new System.DateTime(2026, 5, 4, 12, 0, 0, System.DateTimeKind.Utc),
        RecipeHash: "1111".PadRight(64, '1'),
        VideoContentHash: "2222".PadRight(64, '2'),
        PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
        Title: "CIL Demo",
        Description: "8-step CIL flow",
        Tags: new[] { "cil", "innovation-lock" },
        Language: "en",
        Thumbnails: new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) });

    private static (CilExternalUserFlow.CilFlowReport report, PrivacyBudgetLedger ledger)
        RunFlow(string scope = "cil:flow", double epsMax = 5.0)
    {
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope(scope + ":predict",  epsilonMax: epsMax, deltaMax: 1e-3);
        ledger.RegisterScope(scope + ":simulate", epsilonMax: epsMax, deltaMax: 1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.10, deltaPerCall: 1e-7);

        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var report = CilExternalUserFlow.Run(
            userId: "ext-cil-user",
            saga: saga,
            request: PubReq(),
            cil: CilReq() with { PrivacyScope = scope },
            outcomeModel: new OutcomePredictorModel(),
            experienceModel: new RetentionCurveModel(),
            cache: new InMemoryCognitiveInferenceCache(),
            privacyGate: gate,
            d: D, e: E, n: N);
        return (report, ledger);
    }

    [Fact]
    public void EightStep_Flow_Succeeds_End_To_End()
    {
        var (report, _) = RunFlow();
        Assert.True(report.Success);
        Assert.Equal(8, report.Results.Count);
        Assert.Equal(CilExternalUserFlow.Steps, report.Results.Select(r => r.Step).ToArray());
        Assert.NotNull(report.Audit);
        Assert.True(report.Audit!.Verification.HashMatches);
        Assert.True(report.Audit!.Verification.SignatureValid);
        Assert.False(string.IsNullOrEmpty(report.CognitiveBundleHash));
    }

    [Fact]
    public void EightStep_Flow_Embeds_CIL_Digest_In_Provenance()
    {
        var (report, _) = RunFlow();
        Assert.NotNull(report.Audit);
        var counts = report.Audit!.Provenance.PrimitiveCallCounts;
        var key = counts.Keys.FirstOrDefault(k => k.StartsWith("cil.digest:"));
        Assert.NotNull(key);
        Assert.Equal(12, key!.Substring("cil.digest:".Length).Length);
    }

    [Fact]
    public void Tampering_With_Bundle_Breaks_Cognitive_Verifier()
    {
        var (report, _) = RunFlow();
        var ok = CognitiveVerifier.Verify(report, E, N);
        Assert.True(ok.BundleHashMatches);
        Assert.True(ok.ProvenanceSignatureValid);

        var tampered = report with { Bundle = report.Bundle with { OutcomeDigest = "tampered" } };
        var bad = CognitiveVerifier.Verify(tampered, E, N);
        Assert.False(bad.BundleHashMatches);
        Assert.Contains("MISMATCH", bad.Reason);
    }

    [Fact]
    public void Tampering_With_Provenance_Breaks_Cognitive_Verifier_Signature()
    {
        var (report, _) = RunFlow();
        var tamperedClaim = report.Audit!.Provenance with { VideoContentHash = "00".PadRight(64, '0') };
        var tamperedAudit = report.Audit! with { Provenance = tamperedClaim };
        var bad = CognitiveVerifier.Verify(report with { Audit = tamperedAudit }, E, N);
        Assert.False(bad.ProvenanceSignatureValid);
    }

    [Fact]
    public void Frozen_Scope_Surfaces_As_Failed_CIL_Steps_But_Kit_Step_Still_Ok()
    {
        // Tiny budget — predict will charge then simulate will be denied.
        var ledger = new PrivacyBudgetLedger();
        ledger.RegisterScope("cil:flow:predict",  epsilonMax: 5.0, deltaMax: 1e-3);
        ledger.RegisterScope("cil:flow:simulate", epsilonMax: 0.05, deltaMax: 1e-4); // tiny -> freezes immediately
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.20, deltaPerCall: 1e-7);

        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var report = CilExternalUserFlow.Run(
            userId: "ext", saga: saga, request: PubReq(), cil: CilReq(),
            outcomeModel: new OutcomePredictorModel(),
            experienceModel: new RetentionCurveModel(),
            cache: new InMemoryCognitiveInferenceCache(),
            privacyGate: gate, d: D, e: E, n: N);

        var sim = report.Results.First(r => r.Step == "cil-simulate");
        Assert.False(sim.Ok);
        Assert.False(report.Success);
        // kit-check / recipe / render still ok.
        Assert.True(report.Results.First(r => r.Step == "kit-check").Ok);
        Assert.True(report.Results.First(r => r.Step == "recipe-build").Ok);
    }

    [Fact]
    public void Steps_Are_Exactly_The_Eight_Step_Contract()
    {
        Assert.Equal(new[]
        {
            "kit-check", "recipe-build", "render",
            "cil-predict", "cil-simulate",
            "sign", "publish", "verify",
        }, CilExternalUserFlow.Steps);
    }
}
