// Bharat Cinema OS · N16 sub-step N16.9 · CclLockGate.
//
// 12 facts G-N16-1..G-N16-12. Env RUN_N16_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit cinema.ccl|report-violation.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ccl.V1.Verifier;
using Xunit;

namespace StackDiscipline.N16;

public sealed class CclLockGate
{
    private const string EnvFlag = "RUN_N16_LOCK";
    private const string Ns      = "n16.ccl.report.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string CompRef = "comp-firstmovie-s01";
    private const long   Seed    = 4242L;

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers --------------------------------------------------------

    private static CclAxisDeclaration SignedDecl(int sample, string axis, int expectedBp, int toleranceBp)
    {
        var raw = CclAxisDeclarationSigner.Assemble(CompRef, sample, axis, expectedBp, toleranceBp);
        return CclAxisDeclarationSigner.Sign(raw, D, E, N);
    }

    private static CclAxisObservation SignedObs(int sample, string axis, int observedBp)
    {
        var raw = CclAxisObservationSigner.Assemble(CompRef, sample, axis, observedBp);
        return CclAxisObservationSigner.Sign(raw, D, E, N);
    }

    // Clean fixture: 2 samples × 5 axes. Expected=5000, tolerance=1000.
    // All observed within tolerance ⇒ OverallPass=true, FailCount=0.
    private static (List<CclAxisDeclaration> Decls, List<CclAxisObservation> Obs) CleanFixture()
    {
        var decls = new List<CclAxisDeclaration>();
        var obs   = new List<CclAxisObservation>();
        foreach (var sample in new[] { 0, 1 })
        foreach (var axis   in CclVerificationAxes.Axes)
        {
            decls.Add(SignedDecl(sample, axis, expectedBp: 5000, toleranceBp: 1000));
            obs  .Add(SignedObs (sample, axis, observedBp: 5300));   // delta=300 ≤ 1000
        }
        return (decls, obs);
    }

    // ---- G-N16-1 (ungated) pins ----------------------------------------

    [Fact]
    public void G_N16_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N16_LOCK");
        Ns.Should().Be("n16.ccl.report.lock");
        CclAxisDeclaration.SchemaTag.Should().Be("cinema.ccl.declaration.v1");
        CclAxisObservation.SchemaTag.Should().Be("cinema.ccl.observation.v1");
        CclAxisVerdict.SchemaTag.Should().Be("cinema.ccl.verdict.v1");
        CclVerificationReport.SchemaTag.Should().Be("cinema.ccl.report.v1");
        CclRefusalRecord.SchemaTag.Should().Be("cinema.ccl.refusal.v1");
        CclAxisDeclarationSigner.Ns.Should().Be("cinema.ccl.declaration");
        CclAxisObservationSigner.Ns.Should().Be("cinema.ccl.observation");
        CclAxisVerdictSigner.Ns.Should().Be("cinema.ccl.verdict");
        CclVerificationReportSigner.Ns.Should().Be("cinema.ccl.report");
        CclRefusalRecordSigner.Ns.Should().Be("cinema.ccl.refusal");
        CclVerifier.Ns.Should().Be("cinema.ccl.verifier");
        CclGate.Ns.Should().Be("cinema.ccl.gate");
        CclGate.FamilyNs.Should().Be("cinema.ccl");
        CclGate.AuditDetail.Should().Be("report-violation");
        CclVerificationAxes.Axes.Count.Should().Be(5);
        CclVerificationAxes.Axes[0].Should().Be("axis-attention");
        CclVerificationAxes.Axes[4].Should().Be("axis-rasa");
    }

    // ---- G-N16-2 declaration roundtrip ---------------------------------

    [Fact]
    public void G_N16_2_declaration_roundtrip()
    {
        if (!Active) return;
        var d = SignedDecl(0, CclVerificationAxes.Attention, 5000, 1000);
        CclAxisDeclarationSigner.Verify(d, E, N).Should().BeTrue();
    }

    // ---- G-N16-3 observation roundtrip ---------------------------------

    [Fact]
    public void G_N16_3_observation_roundtrip()
    {
        if (!Active) return;
        var o = SignedObs(0, CclVerificationAxes.Attention, 5300);
        CclAxisObservationSigner.Verify(o, E, N).Should().BeTrue();
    }

    // ---- G-N16-4 report roundtrip --------------------------------------

    [Fact]
    public void G_N16_4_report_roundtrip()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        var raw          = CclVerifier.Verify(decls, obs, CompRef, Seed);
        var signed       = CclVerificationReportSigner.Sign(raw, D, E, N);
        CclVerificationReportSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N16-5 refusal roundtrip --------------------------------------

    [Fact]
    public void G_N16_5_refusal_roundtrip()
    {
        if (!Active) return;
        var raw = CclRefusalRecordSigner.Assemble(CompRef, CclVerificationAxes.Attention, "declaration-unsigned");
        var signed = CclRefusalRecordSigner.Sign(raw, D, E, N);
        CclRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N16-6 G-CCL1 determinism ------------------------------------

    [Fact]
    public void G_N16_6_ccl1_determinism()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        var r1 = CclVerificationReportSigner.Sign(CclVerifier.Verify(decls, obs, CompRef, Seed), D, E, N);
        var r2 = CclVerificationReportSigner.Sign(CclVerifier.Verify(decls, obs, CompRef, Seed), D, E, N);
        r1.VerdictsCsv      .Should().Be(r2.VerdictsCsv);
        r1.BundleHashBlake2b.Should().Be(r2.BundleHashBlake2b);
        r1.SignatureHex     .Should().Be(r2.SignatureHex);
    }

    // ---- G-N16-7 G-CCL6 clean fixture passes ---------------------------

    [Fact]
    public void G_N16_7_ccl6_clean_fixture_passes()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        var report = CclVerifier.Verify(decls, obs, CompRef, Seed);
        report.OverallPass .Should().BeTrue();
        report.VerdictCount.Should().Be(10);
        report.PassCount   .Should().Be(10);
        report.FailCount   .Should().Be(0);
        report.SampleCount .Should().Be(2);
        report.AxisCount   .Should().Be(5);
    }

    // ---- G-N16-8 G-CCL2 attention drift flagged ------------------------

    [Fact]
    public void G_N16_8_ccl2_attention_drift_flagged()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        // Replace the observation at (sample=1, axis-attention) with a drifted one.
        for (var i = 0; i < obs.Count; i++)
        {
            if (obs[i].SampleIndex == 1 && obs[i].Axis == CclVerificationAxes.Attention)
            {
                obs[i] = SignedObs(1, CclVerificationAxes.Attention, observedBp: 9500);  // delta=4500 > tol 1000
                break;
            }
        }
        var report = CclVerifier.Verify(decls, obs, CompRef, Seed);
        report.OverallPass.Should().BeFalse();
        report.FailCount  .Should().Be(1);
        report.PassCount  .Should().Be(9);
        report.VerdictsCsv.Should().Contain("1:axis-attention:");
        report.VerdictsCsv.Should().Contain(":false");
    }

    // ---- G-N16-9 G-CCL3 + CCL4 + CCL5 multi-axis drift -----------------

    [Fact]
    public void G_N16_9_ccl345_multi_axis_drift_flagged()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        for (var i = 0; i < obs.Count; i++)
        {
            if (obs[i].SampleIndex == 0 && obs[i].Axis == CclVerificationAxes.Lipsync)
                obs[i] = SignedObs(0, CclVerificationAxes.Lipsync, 9999);
            else if (obs[i].SampleIndex == 1 && obs[i].Axis == CclVerificationAxes.Continuity)
                obs[i] = SignedObs(1, CclVerificationAxes.Continuity, 9999);
            else if (obs[i].SampleIndex == 0 && obs[i].Axis == CclVerificationAxes.NoIllusion)
                obs[i] = SignedObs(0, CclVerificationAxes.NoIllusion, 9999);
        }
        var report = CclVerifier.Verify(decls, obs, CompRef, Seed);
        report.OverallPass.Should().BeFalse();
        report.FailCount  .Should().Be(3);
        report.PassCount  .Should().Be(7);

        // VerifyAxis directly on a drifted pair returns Pass=false.
        var declLip = SignedDecl(0, CclVerificationAxes.Lipsync, 5000, 1000);
        var obsLip  = SignedObs (0, CclVerificationAxes.Lipsync, 9999);
        var verdict = CclVerifier.VerifyAxis(declLip, obsLip);
        verdict.Pass        .Should().BeFalse();
        verdict.AbsDeltaBp  .Should().Be(4999);
        verdict.ReasonTraceTag.Should().Contain("ccl-axis=axis-lipsync");
        verdict.ReasonTraceTag.Should().Contain("ccl-pass=false");
    }

    // ---- G-N16-10 verifier refusals ------------------------------------

    [Fact]
    public void G_N16_10_verifier_refusals()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();

        Action a1 = () => CclVerifier.Verify(new List<CclAxisDeclaration>(), obs, CompRef, Seed);
        Action a2 = () => CclVerifier.Verify(decls.Take(4).ToList(), obs, CompRef, Seed);
        // unsigned declaration: clear SignatureHex
        var unsignedDecls = decls.ToList();
        unsignedDecls[0]  = unsignedDecls[0] with { SignatureHex = "" };
        Action a3 = () => CclVerifier.Verify(unsignedDecls, obs, CompRef, Seed);
        Action a4 = () => CclAxisDeclarationSigner.Assemble("", 0, CclVerificationAxes.Attention, 5000, 1000);

        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.ccl.verifier|declarations-empty");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.ccl.verifier|declaration-observation-count-mismatch");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.ccl.verifier|declaration-unsigned");
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.ccl.declaration|composition-ref-empty");
    }

    // ---- G-N16-11 Gate refuses tampered report -------------------------

    [Fact]
    public void G_N16_11_gate_refuses_tampered_report()
    {
        if (!Active) return;
        var (decls, obs) = CleanFixture();
        var clean        = CclVerificationReportSigner.Sign(
                              CclVerifier.Verify(decls, obs, CompRef, Seed), D, E, N);
        CclVerificationReportSigner.Verify(clean, E, N).Should().BeTrue();

        // Tamper one row's pass=true → pass=false; clear hashes; re-sign.
        var tamperedCsv = clean.VerdictsCsv.Replace(":true", ":false", StringComparison.Ordinal);
        tamperedCsv.Should().NotBe(clean.VerdictsCsv);
        var mutated     = clean with
        {
            VerdictsCsv       = tamperedCsv,
            // Recalculate count fields so Assemble's pass+fail==verdict invariant holds.
            PassCount         = 0,
            FailCount         = clean.VerdictCount,
            OverallPass       = false,
            BundleHashBlake2b = "",
            SignatureHex      = "",
        };
        var resigned = CclVerificationReportSigner.Sign(mutated, D, E, N);
        CclVerificationReportSigner.Verify(resigned, E, N).Should().BeTrue();

        // Re-Verify(decls, obs) produces the ORIGINAL clean CSV; Gate detects divergence.
        Action act = () => CclGate.Validate(resigned, decls, obs, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ccl|report-violation");
    }

    // ---- G-N16-12 (ungated) G-CCL7 + Charter Rule 13 -------------------

    [Fact]
    public void G_N16_12_no_llm_and_charter_rule_13()
    {
        var types = new[]
        {
            typeof(CclAxisDeclaration),
            typeof(CclAxisObservation),
            typeof(CclAxisVerdict),
            typeof(CclVerificationReport),
            typeof(CclRefusalRecord),
        };
        var forbidden = new[]
        {
            "pixel", "frame", "video",          // Charter Rule 13
            "llm", "caption", "clip", "embedding", "neural",  // G-CCL7 no-LLM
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
