// Bharat Cinema OS · N13 sub-step N13.8 · CasLockGate.
//
// 12 facts G-N13-1..G-N13-12. Env RUN_N13_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit cinema.cas|material-violation.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cas.V1.Shader;
using Xunit;

namespace StackDiscipline.N13;

public sealed class CasLockGate
{
    private const string EnvFlag = "RUN_N13_LOCK";
    private const string Ns      = "n13.cas.shader.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers ---------------------------------------------------------

    private static CasMaterial SignedGoldMaterialTwoLanes()
    {
        var terms = new List<CasTermRow>
        {
            new(CasNativityLanes.Vrindavan, AlphaBp: 6000, BetaBp: 4500, RotMilli: 12000),
            new(CasNativityLanes.Lanka,     AlphaBp: 8500, BetaBp: 3000, RotMilli: -45000),
        };
        var raw = CasMaterialSigner.Assemble("mat-pbr-gold-v1", terms);
        return CasMaterialSigner.Sign(raw, D, E, N);
    }

    private static CasMaterial SignedGoldMaterialNoTerms()
    {
        var raw = CasMaterialSigner.Assemble("mat-pbr-gold-v1", new List<CasTermRow>());
        return CasMaterialSigner.Sign(raw, D, E, N);
    }

    // ---- G-N13-1 (ungated) pins -----------------------------------------

    [Fact]
    public void G_N13_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N13_LOCK");
        Ns.Should().Be("n13.cas.shader.lock");
        CulturalAnisotropyTerm.SchemaTag.Should().Be("cinema.cas.term.v1");
        CasMaterial.SchemaTag.Should().Be("cinema.cas.material.v1");
        CasShaderEvaluation.SchemaTag.Should().Be("cinema.cas.evaluation.v1");
        CasRefusalRecord.SchemaTag.Should().Be("cinema.cas.refusal.v1");
        CulturalAnisotropyTermSigner.Ns.Should().Be("cinema.cas.term");
        CasMaterialSigner.Ns.Should().Be("cinema.cas.material");
        CasShaderEvaluationSigner.Ns.Should().Be("cinema.cas.evaluation");
        CasRefusalRecordSigner.Ns.Should().Be("cinema.cas.refusal");
        CasShaderEvaluator.Ns.Should().Be("cinema.cas.shader");
        CasGate.Ns.Should().Be("cinema.cas.gate");
        CasGate.FamilyNs.Should().Be("cinema.cas");
        CasGate.AuditDetail.Should().Be("material-violation");
        CasShaderEvaluator.SampleCount.Should().Be(64);
        CasNativityLanes.Lanes.Count.Should().Be(5);
        CasNativityLanes.Lanes[0].Should().Be("lane-classical");
    }

    // ---- G-N13-2 CulturalAnisotropyTerm roundtrip -----------------------

    [Fact]
    public void G_N13_2_cultural_anisotropy_term_roundtrip()
    {
        if (!Active) return;
        var raw    = CulturalAnisotropyTermSigner.Assemble(CasNativityLanes.Vrindavan, 6000, 4500, 12000);
        var signed = CulturalAnisotropyTermSigner.Sign(raw, D, E, N);
        CulturalAnisotropyTermSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N13-3 CasMaterial roundtrip ----------------------------------

    [Fact]
    public void G_N13_3_cas_material_roundtrip()
    {
        if (!Active) return;
        var m = SignedGoldMaterialTwoLanes();
        CasMaterialSigner.Verify(m, E, N).Should().BeTrue();
        m.TermCount.Should().Be(2);
        m.AnisotropyTermsCsv.Should().StartWith("lane-lanka:");
    }

    // ---- G-N13-4 CasShaderEvaluation roundtrip --------------------------

    [Fact]
    public void G_N13_4_cas_evaluation_roundtrip()
    {
        if (!Active) return;
        var raw = CasShaderEvaluationSigner.Assemble(
            materialHashBlake2b:           new string('A', 64),
            nativityLane:                  CasNativityLanes.Vrindavan,
            seed:                          7L,
            sampleCount:                   64,
            reasonTraceCsv:                "cas-nativity=lane-vrindavan;cas-alpha-bp=6000;cas-beta-bp=4500;cas-rot-milli=12000;cas-fallback=false",
            highlightIntensityHashBlake2b: new string('B', 64));
        var signed = CasShaderEvaluationSigner.Sign(raw, D, E, N);
        CasShaderEvaluationSigner.Verify(signed, E, N).Should().BeTrue();
        signed.BundleHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N13-5 CasRefusalRecord roundtrip -----------------------------

    [Fact]
    public void G_N13_5_cas_refusal_record_roundtrip()
    {
        if (!Active) return;
        var raw    = CasRefusalRecordSigner.Assemble("mat-pbr-gold-v1", CasNativityLanes.Vrindavan, "material-unsigned");
        var signed = CasRefusalRecordSigner.Sign(raw, D, E, N);
        CasRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N13-6 G-CAS1 evaluator determinism --------------------------

    [Fact]
    public void G_N13_6_evaluator_determinism()
    {
        if (!Active) return;
        var m  = SignedGoldMaterialTwoLanes();
        var e1 = CasShaderEvaluationSigner.Sign(CasShaderEvaluator.Evaluate(m, CasNativityLanes.Vrindavan, 4242L), D, E, N);
        var e2 = CasShaderEvaluationSigner.Sign(CasShaderEvaluator.Evaluate(m, CasNativityLanes.Vrindavan, 4242L), D, E, N);
        e1.HighlightIntensityHashBlake2b.Should().Be(e2.HighlightIntensityHashBlake2b);
        e1.SignatureHex                 .Should().Be(e2.SignatureHex);
    }

    // ---- G-N13-7 G-CAS3 Vrindavan vs Lanka gold DIVERGE -----------------

    [Fact]
    public void G_N13_7_cas3_vrindavan_vs_lanka_gold_diverge()
    {
        if (!Active) return;
        var m  = SignedGoldMaterialTwoLanes();
        var eV = CasShaderEvaluator.Evaluate(m, CasNativityLanes.Vrindavan, 4242L);
        var eL = CasShaderEvaluator.Evaluate(m, CasNativityLanes.Lanka,     4242L);
        eV.HighlightIntensityHashBlake2b.Should().NotBe(eL.HighlightIntensityHashBlake2b);
    }

    // ---- G-N13-8 Safe-default fallback ----------------------------------

    [Fact]
    public void G_N13_8_safe_default_fallback()
    {
        if (!Active) return;
        var m = SignedGoldMaterialNoTerms();
        var e = CasShaderEvaluationSigner.Sign(
                    CasShaderEvaluator.Evaluate(m, CasNativityLanes.Vrindavan, 1L), D, E, N);
        e.ReasonTraceCsv.Should().Contain("cas-fallback=true");
        CasShaderEvaluationSigner.Verify(e, E, N).Should().BeTrue();
    }

    // ---- G-N13-9 Term refuses out-of-range / unknown lane --------------

    [Fact]
    public void G_N13_9_term_refusals()
    {
        if (!Active) return;
        Action a1 = () => CulturalAnisotropyTermSigner.Assemble("lane-unknown", 5000, 5000, 0);
        Action a2 = () => CulturalAnisotropyTermSigner.Assemble(CasNativityLanes.Vrindavan, -1, 5000, 0);
        Action a3 = () => CulturalAnisotropyTermSigner.Assemble(CasNativityLanes.Vrindavan, 5000, 10001, 0);
        Action a4 = () => CulturalAnisotropyTermSigner.Assemble(CasNativityLanes.Vrindavan, 5000, 5000, 400000);
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.term|nativity-lane-not-in-catalogue");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.term|alpha-out-of-range");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.term|beta-out-of-range");
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.term|rotation-out-of-range");
    }

    // ---- G-N13-10 Material refuses duplicate / empty id ----------------

    [Fact]
    public void G_N13_10_material_refusals()
    {
        if (!Active) return;
        var dup = new List<CasTermRow>
        {
            new(CasNativityLanes.Vrindavan, 6000, 4500, 0),
            new(CasNativityLanes.Vrindavan, 7000, 5000, 0),
        };
        Action a1 = () => CasMaterialSigner.Assemble("mat-x", dup);
        Action a2 = () => CasMaterialSigner.Assemble("", new List<CasTermRow>());
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.material|term-lane-duplicate");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.cas.material|base-material-id-empty");
    }

    // ---- G-N13-11 G-CAS2 tamper material → gate refuses -----------------

    [Fact]
    public void G_N13_11_gate_refuses_tampered_material()
    {
        if (!Active) return;
        var m = SignedGoldMaterialTwoLanes();
        var e = CasShaderEvaluationSigner.Sign(
                    CasShaderEvaluator.Evaluate(m, CasNativityLanes.Vrindavan, 4242L), D, E, N);

        // Tamper alphaBp on the Vrindavan term inside the csv, clear hashes,
        // re-sign so material sig verifies but re-Eval diverges.
        var tamperedCsv = m.AnisotropyTermsCsv.Replace(
            "lane-vrindavan:6000:", "lane-vrindavan:9999:", StringComparison.Ordinal);
        var mutated = m with
        {
            AnisotropyTermsCsv  = tamperedCsv,
            MaterialHashBlake2b = "",
            SignatureHex        = "",
        };
        var resigned = CasMaterialSigner.Sign(mutated, D, E, N);
        CasMaterialSigner.Verify(resigned, E, N).Should().BeTrue();

        // The MaterialHash binding will diverge (different hash) ⇒ violation.
        Action act = () => CasGate.Validate(resigned, e, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.cas|material-violation");
    }

    // ---- G-N13-12 (ungated) Charter Rule 13 -----------------------------

    [Fact]
    public void G_N13_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(CulturalAnisotropyTerm),
            typeof(CasMaterial),
            typeof(CasShaderEvaluation),
            typeof(CasRefusalRecord),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}
