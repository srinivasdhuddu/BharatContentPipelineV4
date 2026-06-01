// Bharat Cinema OS · Tier 2.8 · TruthLadderResolver lock gate.
//
// 13 facts. 3 ungated structural pins (G-TL-1/2/3). Rest gated on
// RUN_TRUTHLADDER_LOCK=1.
//
// Reason-trace Ns = "cinema.truthladder.lock".

namespace StackDiscipline.TruthLadder;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TruthLadder.V1;
using Xunit;

public sealed class TruthLadderResolverLockGate
{
    public const string Ns      = "cinema.truthladder.lock";
    public const string EnvFlag = "RUN_TRUTHLADDER_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string PlanHash    = "PLANHASH_PINNED_0000000000000000";
    private const string RequestHash = "REQHASH_PINNED_0000000000000000";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static TruthLadderInput MakeInput(
        int passCount, bool visualPass, bool reflectivePass, bool? operatorDeclared = null)
        => new(
            SourceRequestHashBlake2b:    RequestHash,
            PerformancePlanHashBlake2b:  PlanHash,
            AttestationPassCount:        passCount,
            VisualGatePass:              visualPass,
            ReflectiveCritiquePass:      reflectivePass,
            OperatorDeclaredSlideshow:   operatorDeclared);

    // ── Ungated structural pins ────────────────────────

    [Fact]
    public void G_TL_1_schema_tag_and_required_attestation_count()
    {
        TruthLadderReceipt.SchemaTag
            .Should().Be("cinema.truthladder.verdict.v1", Reason("verdict-schema-drift"));
        TruthLadderInput.SchemaTag
            .Should().Be("cinema.truthladder.input.v1", Reason("input-schema-drift"));
        TruthLadderInput.RequiredAttestationCount
            .Should().Be(8, Reason("required-attestation-count-drift"));
    }

    [Fact]
    public void G_TL_2_verdict_constants_pinned()
    {
        TruthLadderReceipt.VerdictRealCinema       .Should().Be("real-cinema",        Reason("real-cinema-drift"));
        TruthLadderReceipt.VerdictDeclaredSlideshow.Should().Be("declared-slideshow", Reason("declared-slideshow-drift"));
        TruthLadderReceipt.VerdictRefusal          .Should().Be("refusal",            Reason("refusal-drift"));
    }

    [Fact]
    public void G_TL_3_resolver_ns_pinned()
    {
        TruthLadderResolver.Ns.Should().Be("cinema.truthladder", Reason("ns-drift"));
    }

    // ── Env-gated facts ────────────────────────────────

    [Fact]
    public void G_TL_4_all_pass_resolves_real_cinema()
    {
        if (!Active) return;
        var input = MakeInput(8, true, true);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRealCinema, Reason("real-cinema-not-emitted"));
        r.RefusalReason.Should().BeEmpty(Reason("real-cinema-carries-refusal-reason"));
        r.DeclaredSlideshowAccepted.Should().BeFalse(Reason("real-cinema-flagged-as-slideshow"));
    }

    [Fact]
    public void G_TL_5_attestation_short_with_no_operator_downgrade_resolves_refusal()
    {
        if (!Active) return;
        var input = MakeInput(7, true, true);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRefusal, Reason("silent-downgrade-detected"));
        r.RefusalReason.Should().Contain(TruthLadderResolver.ReasonAttestationShort,
            Reason("refusal-reason-missing-attestation-short"));
    }

    [Fact]
    public void G_TL_6_visual_gate_fail_with_no_operator_downgrade_resolves_refusal()
    {
        if (!Active) return;
        var input = MakeInput(8, false, true);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRefusal, Reason("visual-fail-not-refused"));
        r.RefusalReason.Should().Contain(TruthLadderResolver.ReasonVisualGateFailed,
            Reason("refusal-reason-missing-visual"));
    }

    [Fact]
    public void G_TL_7_reflective_fail_with_no_operator_downgrade_resolves_refusal()
    {
        if (!Active) return;
        var input = MakeInput(8, true, false);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRefusal, Reason("reflective-fail-not-refused"));
        r.RefusalReason.Should().Contain(TruthLadderResolver.ReasonReflectiveFailed,
            Reason("refusal-reason-missing-reflective"));
    }

    [Fact]
    public void G_TL_8_operator_downgrade_on_failing_inputs_yields_declared_slideshow()
    {
        if (!Active) return;
        var input = MakeInput(5, false, false, operatorDeclared: true);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictDeclaredSlideshow,
            Reason("operator-downgrade-not-honored"));
        r.DeclaredSlideshowAccepted.Should().BeTrue(Reason("declared-slideshow-not-flagged"));
    }

    [Fact]
    public void G_TL_9_operator_downgrade_on_real_cinema_inputs_still_real_cinema()
    {
        if (!Active) return;
        // Real-cinema bar already met → resolver returns RealCinema even if
        // operator opted into slideshow (real-cinema dominates).
        var input = MakeInput(8, true, true, operatorDeclared: true);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRealCinema,
            Reason("real-cinema-downgraded-by-operator-accept"));
    }

    [Fact]
    public void G_TL_10_operator_null_on_failing_inputs_yields_refusal_not_slideshow()
    {
        if (!Active) return;
        var input = MakeInput(7, true, true, operatorDeclared: null);
        var r = TruthLadderResolver.Resolve(input, D, E, N);
        r.Verdict.Should().Be(TruthLadderReceipt.VerdictRefusal,
            Reason("null-operator-treated-as-downgrade"));
        r.DeclaredSlideshowAccepted.Should().BeFalse(Reason("null-operator-flagged-slideshow"));
    }

    [Fact]
    public void G_TL_11_mint_then_verify_succeeds_for_all_three_verdicts()
    {
        if (!Active) return;
        var real    = TruthLadderResolver.Resolve(MakeInput(8, true, true), D, E, N);
        var slide   = TruthLadderResolver.Resolve(MakeInput(2, false, false, true), D, E, N);
        var refusal = TruthLadderResolver.Resolve(MakeInput(2, false, false), D, E, N);
        TruthLadderResolver.Verify(real,    E, N).Should().BeTrue(Reason("real-verify-rejected"));
        TruthLadderResolver.Verify(slide,   E, N).Should().BeTrue(Reason("slide-verify-rejected"));
        TruthLadderResolver.Verify(refusal, E, N).Should().BeTrue(Reason("refusal-verify-rejected"));
    }

    [Fact]
    public void G_TL_12_tamper_with_verdict_is_rejected()
    {
        if (!Active) return;
        var refusal = TruthLadderResolver.Resolve(MakeInput(2, false, false), D, E, N);
        var tampered = refusal with { Verdict = TruthLadderReceipt.VerdictRealCinema };
        TruthLadderResolver.Verify(tampered, E, N).Should().BeFalse(Reason("verdict-tamper-accepted"));
    }

    [Fact]
    public void G_TL_13_attestation_count_out_of_range_throws()
    {
        if (!Active) return;
        Action act1 = () => TruthLadderResolver.Resolve(MakeInput(-1, true, true), D, E, N);
        Action act2 = () => TruthLadderResolver.Resolve(MakeInput(9,  true, true), D, E, N);
        act1.Should().Throw<InvalidOperationException>(Reason("negative-count-not-thrown"));
        act2.Should().Throw<InvalidOperationException>(Reason("over-count-not-thrown"));
    }
}
