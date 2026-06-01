// Bharat Cinema OS · Tier 2.11 · TwinAb counterfactual lock gate.
//
// 12 facts. 3 ungated structural pins (G-ATAB-1/2/3). Rest gated on
// RUN_TWIN_AB_LOCK=1.
//
// Reason-trace Ns = "cinema.reflect.twin.ab.lock".

namespace StackDiscipline.TwinAbLock;

using System;
using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Field;
using FluentAssertions;
using SharedLibrary.Intelligence.AudienceTwinAb.V1;
using Xunit;

public sealed class TwinAbCounterfactualLockGate
{
    public const string Ns      = "cinema.reflect.twin.ab.lock";
    public const string EnvFlag = "RUN_TWIN_AB_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static EmotionalField BuildField(
        double fear = 0, double hope = 0, double tension = 0, double grief = 0,
        double wonder = 0, double joy = 0, double anger = 0, double calm = 0)
    {
        var arr = new double[8];
        arr[(int)FieldAxis.Fear]    = fear;
        arr[(int)FieldAxis.Hope]    = hope;
        arr[(int)FieldAxis.Tension] = tension;
        arr[(int)FieldAxis.Grief]   = grief;
        arr[(int)FieldAxis.Wonder]  = wonder;
        arr[(int)FieldAxis.Joy]     = joy;
        arr[(int)FieldAxis.Anger]   = anger;
        arr[(int)FieldAxis.Calm]    = calm;
        var cell = new FieldCell("cell-0", ImmutableArray.Create(arr));
        return new EmotionalField(FixedUtc, ImmutableArray.Create(cell), 0.5, 0.1);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_ATAB_1_schema_tag_and_min_divergence_pinned()
    {
        TwinAbReceipt.SchemaTag.Should().Be("cinema.reflect.twin.ab.v1", Reason("schema-drift"));
        TwinAbReceipt.MinDivergenceL1.Should().Be(0.01, Reason("min-divergence-drift"));
    }

    [Fact]
    public void G_ATAB_2_allowed_axes_pinned_to_four()
    {
        TwinAbCounterfactualSigner.AllowedAxes.Length.Should().Be(4, Reason("allowed-axes-count-drift"));
        TwinAbCounterfactualSigner.AllowedAxes.Should().Contain(FieldAxis.Hope,    Reason("hope-missing"));
        TwinAbCounterfactualSigner.AllowedAxes.Should().Contain(FieldAxis.Fear,    Reason("fear-missing"));
        TwinAbCounterfactualSigner.AllowedAxes.Should().Contain(FieldAxis.Tension, Reason("tension-missing"));
        TwinAbCounterfactualSigner.AllowedAxes.Should().Contain(FieldAxis.Calm,    Reason("calm-missing"));
    }

    [Fact]
    public void G_ATAB_3_signer_ns_pinned()
    {
        TwinAbCounterfactualSigner.Ns.Should().Be("cinema.reflect.twin.ab", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_ATAB_4_hope_inversion_on_positive_field_diverges()
    {
        if (!Active) return;
        var f = BuildField(hope: 0.9, joy: 0.5, fear: 0.1);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Hope, D, E, N);
        r.DivergenceL1.Should().BeGreaterThan(TwinAbReceipt.MinDivergenceL1, Reason("hope-inversion-too-small"));
        r.InvertedAxisName.Should().Be("Hope", Reason("inverted-axis-name-drift"));
    }

    [Fact]
    public void G_ATAB_5_fear_inversion_on_negative_field_diverges()
    {
        if (!Active) return;
        var f = BuildField(fear: 0.9, grief: 0.5, hope: 0.1);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Fear, D, E, N);
        r.DivergenceL1.Should().BeGreaterThan(TwinAbReceipt.MinDivergenceL1, Reason("fear-inversion-too-small"));
    }

    [Fact]
    public void G_ATAB_6_disallowed_axis_throws()
    {
        if (!Active) return;
        var f = BuildField(joy: 0.5);
        Action act = () => TwinAbCounterfactualSigner.Mint(f, FieldAxis.Joy, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("joy-axis-accepted-as-counterfactual"));
    }

    [Fact]
    public void G_ATAB_7_empty_field_throws()
    {
        if (!Active) return;
        var empty = new EmotionalField(FixedUtc, ImmutableArray<FieldCell>.Empty, 0.5, 0.1);
        Action act = () => TwinAbCounterfactualSigner.Mint(empty, FieldAxis.Hope, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-field-accepted"));
    }

    [Fact]
    public void G_ATAB_8_below_min_divergence_throws()
    {
        if (!Active) return;
        // A field with every channel = 0.5 — inverting Calm flips a balanced contribution.
        // To force below-min divergence we use a field where the inverted axis is symmetric
        // contribution to both valence and arousal in a way that mostly cancels out:
        // Inverting Calm only changes valence; if valence is already saturated/near zero,
        // the divergence may be tiny. Construct: all zero except calm=0.5, no contributions to arousal.
        var f = BuildField(calm: 0.500001);
        // Calm contributes +calm to valence. Project: val = 0.500001 / 1 = 0.500001 (clamped to itself).
        // Invert calm to 0.499999 → val = 0.499999. dV ≈ 2e-6 ≪ 0.01. dA = 0. dR = |val|*aro=0.
        Action act = () => TwinAbCounterfactualSigner.Mint(f, FieldAxis.Calm, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("below-min-divergence-accepted"));
    }

    [Fact]
    public void G_ATAB_9_mint_then_verify_succeeds()
    {
        if (!Active) return;
        var f = BuildField(hope: 0.7, joy: 0.4, fear: 0.2);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Hope, D, E, N);
        TwinAbCounterfactualSigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected-fresh-mint"));
    }

    [Fact]
    public void G_ATAB_10_tamper_with_divergence_breaks_verify()
    {
        if (!Active) return;
        var f = BuildField(hope: 0.8, joy: 0.4);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Hope, D, E, N);
        var tampered = r with { DivergenceL1 = r.DivergenceL1 + 0.5 };
        TwinAbCounterfactualSigner.Verify(tampered, E, N).Should().BeFalse(Reason("divergence-tamper-accepted"));
    }

    [Fact]
    public void G_ATAB_11_actual_and_counterfactual_carry_required_metrics()
    {
        if (!Active) return;
        var f = BuildField(hope: 0.6, fear: 0.3, anger: 0.2);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Hope, D, E, N);
        r.ActualValence           .Should().NotBe(r.CounterfactualValence,
            Reason("actual-counter-valence-equal-after-hope-invert"));
        r.ActualResonance         .Should().BeGreaterOrEqualTo(0.0, Reason("actual-resonance-negative"));
        r.CounterfactualResonance .Should().BeGreaterOrEqualTo(0.0, Reason("counter-resonance-negative"));
    }

    [Fact]
    public void G_ATAB_12_below_min_divergence_receipt_rejected_by_verify_even_if_signed()
    {
        if (!Active) return;
        // Build a legitimate receipt then forcibly drop divergence below threshold
        // (simulates a corrupted store) — Verify must refuse.
        var f = BuildField(hope: 0.7, joy: 0.3);
        var r = TwinAbCounterfactualSigner.Mint(f, FieldAxis.Hope, D, E, N);
        var corrupted = r with { DivergenceL1 = 0.0 };
        TwinAbCounterfactualSigner.Verify(corrupted, E, N).Should().BeFalse(Reason("zero-divergence-accepted"));
    }
}
