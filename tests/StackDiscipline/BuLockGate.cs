// Bharat Cinema OS · N17 sub-step N17.9 · BuLockGate.
//
// 12 facts G-N17-1..G-N17-12. Env RUN_N17_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit cinema.bu|report-violation.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bu.V1.Upscaler;
using Xunit;

namespace StackDiscipline.N17;

public sealed class BuLockGate
{
    private const string EnvFlag = "RUN_N17_LOCK";
    private const string Ns      = "n17.bu.report.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string JobRef = "job-firstmovie-bu-s01";
    private const long   Seed   = 9001L;

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers --------------------------------------------------------

    // Source 100x100, scale 20000bp (2x), target 200x200 — exact integer.
    private static BuUpscaleRequest SignedReq(int sample, string kernel)
    {
        var raw = BuUpscaleRequestSigner.Assemble(
            jobRef:         JobRef,
            sampleIndex:    sample,
            sourceRef:      "src-" + sample,
            sourceWidth:    100,
            sourceHeight:   100,
            targetWidth:    200,
            targetHeight:   200,
            scaleFactorBp:  20000,
            kernel:         kernel);
        return BuUpscaleRequestSigner.Sign(raw, D, E, N);
    }

    private static BuUpscaleOutcome SignedOut(int sample, int actualW = 200, int actualH = 200)
    {
        var raw = BuUpscaleOutcomeSigner.Assemble(
            jobRef:             JobRef,
            sampleIndex:        sample,
            targetRef:          "tgt-" + sample,
            actualTargetWidth:  actualW,
            actualTargetHeight: actualH);
        return BuUpscaleOutcomeSigner.Sign(raw, D, E, N);
    }

    // Clean fixture: 2 samples × 4 kernels. Each (sample, kernel) row needs
    // a distinct outcome match — match key is (JobRef, SampleIndex) only,
    // so per sample we need ONE outcome reused; but Verify expects
    // 1:1 count parity. To meet 1:1 we generate one request per kernel,
    // one outcome per request (using the same sample twice etc.). Since
    // VerifyAxis pairs each req with the first matching outcome, all
    // 4 kernel requests at sample=0 will pair with whichever sample=0
    // outcome appears first. So we keep counts equal by emitting one
    // outcome per request, all reporting the same clean dimensions.
    private static (List<BuUpscaleRequest> Reqs, List<BuUpscaleOutcome> Outs) CleanFixture()
    {
        var reqs = new List<BuUpscaleRequest>();
        var outs = new List<BuUpscaleOutcome>();
        foreach (var sample in new[] { 0, 1 })
        foreach (var kernel in BuUpscaleKernels.Kernels)
        {
            reqs.Add(SignedReq(sample, kernel));
            outs.Add(SignedOut(sample));
        }
        return (reqs, outs);
    }

    // ---- G-N17-1 (ungated) pins ----------------------------------------

    [Fact]
    public void G_N17_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N17_LOCK");
        Ns.Should().Be("n17.bu.report.lock");
        BuUpscaleRequest.SchemaTag.Should().Be("cinema.bu.request.v1");
        BuUpscaleOutcome.SchemaTag.Should().Be("cinema.bu.outcome.v1");
        BuUpscaleVerdict.SchemaTag.Should().Be("cinema.bu.verdict.v1");
        BuUpscaleReport.SchemaTag.Should().Be("cinema.bu.report.v1");
        BuRefusalRecord.SchemaTag.Should().Be("cinema.bu.refusal.v1");
        BuUpscaleRequestSigner.Ns.Should().Be("cinema.bu.request");
        BuUpscaleOutcomeSigner.Ns.Should().Be("cinema.bu.outcome");
        BuUpscaleVerdictSigner.Ns.Should().Be("cinema.bu.verdict");
        BuUpscaleReportSigner.Ns.Should().Be("cinema.bu.report");
        BuRefusalRecordSigner.Ns.Should().Be("cinema.bu.refusal");
        BuUpscaler.Ns.Should().Be("cinema.bu.upscaler");
        BuGate.Ns.Should().Be("cinema.bu.gate");
        BuGate.FamilyNs.Should().Be("cinema.bu");
        BuGate.AuditDetail.Should().Be("report-violation");
        BuUpscaleKernels.Kernels.Count.Should().Be(4);
        BuUpscaleKernels.Kernels[0].Should().Be("kernel-bicubic");
        BuUpscaleKernels.Kernels[3].Should().Be("kernel-nearest");
    }

    // ---- G-N17-2 request roundtrip --------------------------------------

    [Fact]
    public void G_N17_2_request_roundtrip()
    {
        if (!Active) return;
        var r = SignedReq(0, BuUpscaleKernels.Bicubic);
        BuUpscaleRequestSigner.Verify(r, E, N).Should().BeTrue();
    }

    // ---- G-N17-3 outcome roundtrip --------------------------------------

    [Fact]
    public void G_N17_3_outcome_roundtrip()
    {
        if (!Active) return;
        var o = SignedOut(0);
        BuUpscaleOutcomeSigner.Verify(o, E, N).Should().BeTrue();
    }

    // ---- G-N17-4 verdict roundtrip --------------------------------------

    [Fact]
    public void G_N17_4_verdict_roundtrip()
    {
        if (!Active) return;
        var raw = BuUpscaleVerdictSigner.Assemble(
            jobRef:               JobRef,
            sampleIndex:          0,
            kernel:               BuUpscaleKernels.Bicubic,
            expectedTargetWidth:  200, expectedTargetHeight: 200,
            actualTargetWidth:    200, actualTargetHeight:   200,
            pass:                 true,
            reasonTraceTag:       "bu-pass=true");
        var signed = BuUpscaleVerdictSigner.Sign(raw, D, E, N);
        BuUpscaleVerdictSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N17-5 refusal roundtrip --------------------------------------

    [Fact]
    public void G_N17_5_refusal_roundtrip()
    {
        if (!Active) return;
        var raw = BuRefusalRecordSigner.Assemble(JobRef, BuUpscaleKernels.Bicubic, "request-unsigned");
        var signed = BuRefusalRecordSigner.Sign(raw, D, E, N);
        BuRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N17-6 report roundtrip ---------------------------------------

    [Fact]
    public void G_N17_6_report_roundtrip()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();
        var raw          = BuUpscaler.Verify(reqs, outs, JobRef, Seed);
        var signed       = BuUpscaleReportSigner.Sign(raw, D, E, N);
        BuUpscaleReportSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N17-7 = G-BU1 determinism ------------------------------------

    [Fact]
    public void G_N17_7_bu1_determinism()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();
        var r1 = BuUpscaleReportSigner.Sign(BuUpscaler.Verify(reqs, outs, JobRef, Seed), D, E, N);
        var r2 = BuUpscaleReportSigner.Sign(BuUpscaler.Verify(reqs, outs, JobRef, Seed), D, E, N);
        r1.VerdictsCsv      .Should().Be(r2.VerdictsCsv);
        r1.BundleHashBlake2b.Should().Be(r2.BundleHashBlake2b);
        r1.SignatureHex     .Should().Be(r2.SignatureHex);
    }

    // ---- G-N17-8 = G-BU6 clean fixture passes ---------------------------

    [Fact]
    public void G_N17_8_bu6_clean_fixture_passes()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();
        var report = BuUpscaler.Verify(reqs, outs, JobRef, Seed);
        report.OverallPass .Should().BeTrue();
        report.VerdictCount.Should().Be(8);
        report.PassCount   .Should().Be(8);
        report.FailCount   .Should().Be(0);
        report.SampleCount .Should().Be(2);
        report.KernelCount .Should().Be(4);
    }

    // ---- G-N17-9 = G-BU2 ∪ G-BU3 dimension mismatch flagged -------------

    [Fact]
    public void G_N17_9_bu23_dimension_mismatch_flagged()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();
        // Find the FIRST outcome at sample=1 (since BuUpscaler matches by
        // (JobRef, SampleIndex) only and takes the first match) and replace
        // it with a mismatched-dimension outcome. All sample=1 requests
        // (4 kernels) will pair with this same outcome → 4 fails.
        for (var i = 0; i < outs.Count; i++)
        {
            if (outs[i].SampleIndex == 1)
            {
                outs[i] = SignedOut(1, actualW: 199, actualH: 200);
                break;
            }
        }
        var report = BuUpscaler.Verify(reqs, outs, JobRef, Seed);
        report.OverallPass.Should().BeFalse();
        report.FailCount  .Should().Be(4);
        report.PassCount  .Should().Be(4);
        report.VerdictsCsv.Should().Contain(":199:200:false");

        // Direct VerifySample on a mismatched pair returns Pass=false.
        var req = SignedReq(1, BuUpscaleKernels.Lanczos3);
        var bad = SignedOut(1, actualW: 199, actualH: 200);
        var v   = BuUpscaler.VerifySample(req, bad);
        v.Pass.Should().BeFalse();
        v.ReasonTraceTag.Should().Contain("bu-actual-target=199x200");
        v.ReasonTraceTag.Should().Contain("bu-pass=false");
    }

    // ---- G-N17-10 verifier refusals -------------------------------------

    [Fact]
    public void G_N17_10_verifier_refusals()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();

        Action a1 = () => BuUpscaler.Verify(new List<BuUpscaleRequest>(), outs, JobRef, Seed);
        Action a2 = () => BuUpscaler.Verify(reqs.Take(7).ToList(), outs, JobRef, Seed);
        var unsignedReqs = reqs.ToList();
        unsignedReqs[0]  = unsignedReqs[0] with { SignatureHex = "" };
        Action a3 = () => BuUpscaler.Verify(unsignedReqs, outs, JobRef, Seed);
        Action a4 = () => BuUpscaleRequestSigner.Assemble(
            jobRef: "", sampleIndex: 0, sourceRef: "s", sourceWidth: 100,
            sourceHeight: 100, targetWidth: 200, targetHeight: 200,
            scaleFactorBp: 20000, kernel: BuUpscaleKernels.Bicubic);

        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.bu.upscaler|requests-empty");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.bu.upscaler|request-outcome-count-mismatch");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.bu.upscaler|request-unsigned");
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.bu.request|job-ref-empty");
    }

    // ---- G-N17-11 = G-BU4 Gate refuses tampered report ------------------

    [Fact]
    public void G_N17_11_bu4_gate_refuses_tampered_report()
    {
        if (!Active) return;
        var (reqs, outs) = CleanFixture();
        var clean        = BuUpscaleReportSigner.Sign(
                              BuUpscaler.Verify(reqs, outs, JobRef, Seed), D, E, N);
        BuUpscaleReportSigner.Verify(clean, E, N).Should().BeTrue();

        var tamperedCsv = clean.VerdictsCsv.Replace(":true", ":false", StringComparison.Ordinal);
        tamperedCsv.Should().NotBe(clean.VerdictsCsv);
        var mutated     = clean with
        {
            VerdictsCsv       = tamperedCsv,
            PassCount         = 0,
            FailCount         = clean.VerdictCount,
            OverallPass       = false,
            BundleHashBlake2b = "",
            SignatureHex      = "",
        };
        var resigned = BuUpscaleReportSigner.Sign(mutated, D, E, N);
        BuUpscaleReportSigner.Verify(resigned, E, N).Should().BeTrue();

        Action act = () => BuGate.Validate(resigned, reqs, outs, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.bu|report-violation");
    }

    // ---- G-N17-12 (ungated) G-BU5 + G-BU7 + Charter Rule 13 -------------

    [Fact]
    public void G_N17_12_no_engine_and_charter_rule_13()
    {
        var types = new[]
        {
            typeof(BuUpscaleRequest),
            typeof(BuUpscaleOutcome),
            typeof(BuUpscaleVerdict),
            typeof(BuUpscaleReport),
            typeof(BuRefusalRecord),
        };
        var forbidden = new[]
        {
            "pixel", "frame", "video",                       // Charter Rule 13
            "gan", "diffusion", "neural", "weights", "model", // G-BU7 no-engine
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            foreach (var bad in forbidden)
                name.Should().NotContain(bad, $"on {t.Name}.{prop.Name}");
        }
    }
}
