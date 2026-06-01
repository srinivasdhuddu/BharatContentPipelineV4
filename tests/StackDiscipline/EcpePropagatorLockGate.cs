// Bharat Cinema OS · Tier 3.2 (BE-12) · ECPE lock gate.
//
// 13 facts. 3 ungated structural pins + 10 env-gated under
// RUN_BE12_ECPE_LOCK=1.

namespace StackDiscipline.Be12EcpeLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ecpe.V1;
using Xunit;

public sealed class EcpePropagatorLockGate
{
    public const string Ns      = "cinema.metaphysics.ecpe.lock";
    public const string EnvFlag = "RUN_BE12_ECPE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static EmotionField ZeroField() => new(0, 0, 0, 0, 0, 0, 0, 0, 0);
    private static EmotionField MidField()  => new(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);

    private static EmotionImpulse Imp(EmotionFieldId f, double i, long ts = 0) =>
        new(f, (int)f, i, ts);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_ECPE_1_schema_tags_pinned()
    {
        EmotionField   .SchemaTag.Should().Be("cinema.metaphysics.ecpe.field.v1",        Reason("field-schema-drift"));
        EmotionImpulse .SchemaTag.Should().Be("cinema.metaphysics.ecpe.impulse.v1",      Reason("imp-schema-drift"));
        EcpeStepReceipt.SchemaTag.Should().Be("cinema.metaphysics.ecpe.step-receipt.v1", Reason("rcpt-schema-drift"));
    }

    [Fact]
    public void G_ECPE_2_channel_and_lambda_invariants()
    {
        EmotionField.ChannelCount     .Should().Be(9,   Reason("channel-count-drift"));
        EmotionField.ChannelMin       .Should().Be(0.0, Reason("min-drift"));
        EmotionField.ChannelMax       .Should().Be(1.0, Reason("max-drift"));
        EmotionImpulse.IntensityMin   .Should().Be(0.0, Reason("intensity-min-drift"));
        EmotionImpulse.IntensityMax   .Should().Be(1.0, Reason("intensity-max-drift"));
        EcpeStepReceipt.DecayLambdaMin.Should().Be(0.0, Reason("lambda-min-drift"));
        EcpeStepReceipt.DecayLambdaMax.Should().Be(0.5, Reason("lambda-max-courant-drift"));
    }

    [Fact]
    public void G_ECPE_3_namespaces_pinned()
    {
        EcpePropagator.Ns.Should().Be("cinema.metaphysics.ecpe.propagator", Reason("propagator-ns-drift"));
        EcpeStepSigner.Ns.Should().Be("cinema.metaphysics.ecpe.step",       Reason("signer-ns-drift"));
        ((int)EmotionFieldId.Bhaya)    .Should().Be(1, Reason("rasa-bhaya-ordinal"));
        ((int)EmotionFieldId.Shringara).Should().Be(9, Reason("rasa-shringara-ordinal"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_ECPE_4_decay_with_no_impulse_shrinks_field()
    {
        if (!Active) return;
        var post = EcpePropagator.Step(MidField(), Array.Empty<EmotionImpulse>(), 0.5);
        foreach (var v in post.AsArray()) v.Should().Be(0.25, Reason("decay-formula-wrong"));
    }

    [Fact]
    public void G_ECPE_5_total_impulse_mass_conserved_on_receipt()
    {
        if (!Active) return;
        var imps = new EmotionImpulse[]
        {
            Imp(EmotionFieldId.Bhaya,     0.30, 0),
            Imp(EmotionFieldId.Karuna,    0.20, 1),
            Imp(EmotionFieldId.Shringara, 0.10, 2),
        };
        var r = EcpeStepSigner.Mint("scene-1/f0", ZeroField(), imps, 0.0, D, E, N);
        r.TotalImpulseMass.Should().BeApproximately(0.60, 1e-12, Reason("mass-not-conserved"));
    }

    [Fact]
    public void G_ECPE_6_step_clamps_above_one()
    {
        if (!Active) return;
        var pre  = new EmotionField(0.9, 0, 0, 0, 0, 0, 0, 0, 0);
        var post = EcpePropagator.Step(pre, new[] { Imp(EmotionFieldId.Bhaya, 0.5) }, 0.0);
        post.Bhaya.Should().Be(1.0, Reason("clamp-above-broken"));
    }

    [Fact]
    public void G_ECPE_7_step_determinism_byte_identical()
    {
        if (!Active) return;
        var imps = new[]
        {
            Imp(EmotionFieldId.Bhaya,  0.2, 0),
            Imp(EmotionFieldId.Karuna, 0.3, 1),
        };
        var a = EcpePropagator.Step(MidField(), imps, 0.1);
        var b = EcpePropagator.Step(MidField(), imps, 0.1);
        a.AsArray().Should().Equal(b.AsArray(), Reason("nondeterministic"));
    }

    [Fact]
    public void G_ECPE_8_ordinal_sort_makes_impulse_order_irrelevant()
    {
        if (!Active) return;
        var fwd = new[] { Imp(EmotionFieldId.Bhaya, 0.2, 0), Imp(EmotionFieldId.Karuna, 0.3, 1) };
        var rev = new[] { Imp(EmotionFieldId.Karuna, 0.3, 1), Imp(EmotionFieldId.Bhaya, 0.2, 0) };
        var a = EcpePropagator.Step(ZeroField(), fwd, 0.0);
        var b = EcpePropagator.Step(ZeroField(), rev, 0.0);
        a.AsArray().Should().Equal(b.AsArray(), Reason("order-sensitive"));
    }

    [Fact]
    public void G_ECPE_9_mint_and_verify()
    {
        if (!Active) return;
        var r = EcpeStepSigner.Mint("scene-1/f0", MidField(),
            new[] { Imp(EmotionFieldId.Vira, 0.4, 7) }, 0.1, D, E, N);
        EcpeStepSigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected"));
        r.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length-drift"));
    }

    [Fact]
    public void G_ECPE_10_post_field_forgery_breaks_verify()
    {
        if (!Active) return;
        var r   = EcpeStepSigner.Mint("scene-1/f0", MidField(),
            new[] { Imp(EmotionFieldId.Hasya, 0.2, 0) }, 0.05, D, E, N);
        var bad = r with { PostField = ZeroField() };
        EcpeStepSigner.Verify(bad, E, N).Should().BeFalse(Reason("post-forgery-accepted"));
    }

    [Fact]
    public void G_ECPE_11_lambda_out_of_courant_throws()
    {
        if (!Active) return;
        Action act = () => EcpePropagator.Step(MidField(), Array.Empty<EmotionImpulse>(), 0.75);
        act.Should().Throw<InvalidOperationException>(Reason("lambda-out-of-courant-accepted"));
    }

    [Fact]
    public void G_ECPE_12_impulse_intensity_over_one_throws()
    {
        if (!Active) return;
        Action act = () => EcpePropagator.Step(MidField(),
            new[] { Imp(EmotionFieldId.Adbhuta, 1.5) }, 0.0);
        act.Should().Throw<InvalidOperationException>(Reason("intensity-over-one-accepted"));
    }

    [Fact]
    public void G_ECPE_13_field_out_of_range_throws()
    {
        if (!Active) return;
        var bad = new EmotionField(1.5, 0, 0, 0, 0, 0, 0, 0, 0);
        Action act = () => EcpePropagator.Step(bad, Array.Empty<EmotionImpulse>(), 0.0);
        act.Should().Throw<InvalidOperationException>(Reason("field-out-of-range-accepted"));
    }
}
