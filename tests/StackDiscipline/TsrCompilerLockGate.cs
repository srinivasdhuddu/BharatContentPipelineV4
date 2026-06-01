// Bharat Cinema OS · Tier 3.6 · TSR lock gate. 14 facts.

namespace StackDiscipline.Tier36TsrLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Observer.V1;
using SharedLibrary.Intelligence.Tsr.V1;
using Xunit;

public sealed class TsrCompilerLockGate
{
    public const string Ns      = "cinema.metaphysics.tsr.lock";
    public const string EnvFlag = "RUN_TSR_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static LivedState ZeroTension() => new(0, 0, 0, 0, 0, 0, 0);
    private static LivedState MaxTension()  => new(0, 0, 0, 0, 0, 1, 0);

    private static SubjectiveTimeCurve DilatingCurve(string id = "arjuna")
    {
        // 1 unit of objective time → 2 units of subjective time (slope = 2, dilation)
        var knots = new List<SubjectiveTimeKnot>
        {
            new(0.0, 0.0),
            new(1.0, 2.0),
            new(2.0, 4.0),
        };
        return TsrCurveSigner.Mint(id, knots, D, E, N);
    }

    private static SubjectiveTimeCurve IdentityCurve(string id = "krishna")
    {
        var knots = new List<SubjectiveTimeKnot> { new(0.0, 0.0), new(1.0, 1.0), new(2.0, 2.0) };
        return TsrCurveSigner.Mint(id, knots, D, E, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_TSR_1_schema_tags_pinned()
    {
        SubjectiveTimeKnot .SchemaTag.Should().Be("cinema.metaphysics.tsr.knot.v1",  Reason("knot-schema-drift"));
        SubjectiveTimeCurve.SchemaTag.Should().Be("cinema.metaphysics.tsr.curve.v1", Reason("curve-schema-drift"));
        TsrRenderHints     .SchemaTag.Should().Be("cinema.metaphysics.tsr.hints.v1", Reason("hints-schema-drift"));
    }

    [Fact]
    public void G_TSR_2_canon_invariants_pinned()
    {
        SubjectiveTimeCurve.MinKnots             .Should().Be(2,    Reason("min-knots-drift"));
        TsrRenderHints.FactorMin                 .Should().Be(0.25, Reason("factor-min-drift"));
        TsrRenderHints.FactorMax                 .Should().Be(4.0,  Reason("factor-max-drift"));
        TsrRenderHints.TensionGainCoefficient    .Should().Be(1.0,  Reason("tension-gain-drift"));
    }

    [Fact]
    public void G_TSR_3_namespaces_pinned()
    {
        TsrCompiler   .Ns.Should().Be("cinema.metaphysics.tsr.compiler", Reason("compiler-ns"));
        TsrCurveSigner.Ns.Should().Be("cinema.metaphysics.tsr.curve",    Reason("curve-ns"));
        TsrHintsSigner.Ns.Should().Be("cinema.metaphysics.tsr.hints",    Reason("hints-ns"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_TSR_4_curve_mint_verify_round_trip()
    {
        if (!Active) return;
        var c = DilatingCurve();
        TsrCurveSigner.Verify(c, E, N).Should().BeTrue(Reason("curve-verify-rejected"));
        c.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length"));
    }

    [Fact]
    public void G_TSR_5_evaluate_at_knot_returns_knot_value()
    {
        if (!Active) return;
        var c = DilatingCurve();
        var (subj, _) = TsrCompiler.Evaluate(c, 1.0);
        subj.Should().BeApproximately(2.0, 1e-12, Reason("knot-interp-broken"));
    }

    [Fact]
    public void G_TSR_6_linear_interpolation_midpoint()
    {
        if (!Active) return;
        var c = DilatingCurve();
        var (subj, slope) = TsrCompiler.Evaluate(c, 0.5);
        subj .Should().BeApproximately(1.0, 1e-12, Reason("midpoint-interp"));
        slope.Should().BeApproximately(2.0, 1e-12, Reason("slope-wrong"));
    }

    [Fact]
    public void G_TSR_7_dilating_vs_identity_observers_emit_distinct_hints()
    {
        if (!Active) return;
        var dil = DilatingCurve("arjuna");
        var idn = IdentityCurve("krishna");
        var zero = ZeroTension();
        var hDil = TsrCompiler.EmitHints(dil, 0.5, zero, D, E, N);
        var hIdn = TsrCompiler.EmitHints(idn, 0.5, zero, D, E, N);
        hDil.MotionBlurFactor.Should().NotBe(hIdn.MotionBlurFactor, Reason("subjectivity-collapsed"));
        hDil.MotionBlurFactor.Should().BeGreaterThan(hIdn.MotionBlurFactor, Reason("dilation-not-amplified"));
    }

    [Fact]
    public void G_TSR_8_tension_increases_modulated_slope()
    {
        if (!Active) return;
        var c    = DilatingCurve();
        var hLo  = TsrCompiler.EmitHints(c, 0.5, ZeroTension(), D, E, N);
        var hHi  = TsrCompiler.EmitHints(c, 0.5, MaxTension(),  D, E, N);
        hHi.ModulatedSlope.Should().BeGreaterThan(hLo.ModulatedSlope, Reason("tension-not-amplifying"));
        // Raw slope unchanged by tension.
        hHi.RawSlope.Should().Be(hLo.RawSlope, Reason("raw-slope-tension-leak"));
    }

    [Fact]
    public void G_TSR_9_hints_factors_clamped()
    {
        if (!Active) return;
        var c = DilatingCurve();
        var h = TsrCompiler.EmitHints(c, 0.5, MaxTension(), D, E, N);
        h.MotionBlurFactor  .Should().BeInRange(TsrRenderHints.FactorMin, TsrRenderHints.FactorMax, Reason("blur-unclamped"));
        h.SoundStretchFactor.Should().BeInRange(TsrRenderHints.FactorMin, TsrRenderHints.FactorMax, Reason("stretch-unclamped"));
        h.CutTempoMultiplier.Should().BeInRange(TsrRenderHints.FactorMin, TsrRenderHints.FactorMax, Reason("tempo-unclamped"));
    }

    [Fact]
    public void G_TSR_10_eval_outside_curve_throws()
    {
        if (!Active) return;
        var c = DilatingCurve();
        Action act = () => TsrCompiler.Evaluate(c, 99.0);
        act.Should().Throw<InvalidOperationException>(Reason("out-of-curve-accepted"));
    }

    [Fact]
    public void G_TSR_11_non_ascending_knots_rejected()
    {
        if (!Active) return;
        var bad = new List<SubjectiveTimeKnot>
        {
            new(0.0, 0.0),
            new(1.0, 1.0),
            new(1.0, 2.0),  // duplicate t_obj
        };
        Action act = () => TsrCurveSigner.Mint("x", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("dup-knot-accepted"));
    }

    [Fact]
    public void G_TSR_12_subj_time_non_decreasing_required()
    {
        if (!Active) return;
        var bad = new List<SubjectiveTimeKnot>
        {
            new(0.0, 1.0),
            new(1.0, 0.5),  // subjective time decreases
        };
        Action act = () => TsrCurveSigner.Mint("x", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("decreasing-subj-accepted"));
    }

    [Fact]
    public void G_TSR_13_tampered_curve_fails_verify()
    {
        if (!Active) return;
        var c   = DilatingCurve();
        var bad = c with { Knots = new List<SubjectiveTimeKnot> { new(0.0, 0.0), new(1.0, 99.0), new(2.0, 100.0) } };
        TsrCurveSigner.Verify(bad, E, N).Should().BeFalse(Reason("tampered-curve-accepted"));
    }

    [Fact]
    public void G_TSR_14_hints_forgery_breaks_verify()
    {
        if (!Active) return;
        var c   = DilatingCurve();
        var h   = TsrCompiler.EmitHints(c, 0.5, ZeroTension(), D, E, N);
        var bad = h with { MotionBlurFactor = 0.25 };  // tamper recorded hint
        TsrHintsSigner.Verify(bad, E, N).Should().BeFalse(Reason("hints-forgery-accepted"));
    }
}
