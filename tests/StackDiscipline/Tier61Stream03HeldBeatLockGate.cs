// Bharat Cinema OS · Tier 6.1 / Stream 03 — HeldBeat primitive lock gate.
// Env: RUN_TIER6_1_HELDBEAT_LOCK=1
// Class name uses "HeldBeat" — no "live" substring.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Motion.V2;
using Xunit;

namespace StackDiscipline.Tier61Stream03HeldBeatLockGate;

public sealed class Tier61Stream03HeldBeatLockGate
{
    private const string Ns = "runtime.motion.v2.held-beat";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_1_HELDBEAT_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    // ── ungated ───────────────────────────────────────────────────
    [Fact] public void Schema_Pinned()       => HeldBeatPrimitive.SchemaTag.Should().Be("runtime.motion.v2.held-beat.v1");
    [Fact] public void Ns_Pinned()           => HeldBeatDeriver.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()       => HeldBeatDeriver.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Max_Duration_Six()    => HeldBeatPrimitive.MaxDurationSeconds.Should().Be(6.0);
    [Fact] public void Hold_Threshold_One()  => HeldBeatPrimitive.HoldThresholdSeconds.Should().Be(1.0);

    // ── env-gated ─────────────────────────────────────────────────
    [Fact] public void Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = HeldBeatDeriver.Derive(MakeEns("b1"), D, E, N);
        HeldBeatDeriver.Verify(p, E, N).Should().BeTrue();
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", awe: 0.9, divinity: 0.9);
        var a = HeldBeatDeriver.Derive(t, D, E, N);
        var b = HeldBeatDeriver.Derive(t, D, E, N);
        a.PrimitiveHashBlake2b.Should().Be(b.PrimitiveHashBlake2b);
        a.DurationSeconds.Should().Be(b.DurationSeconds);
    }

    [Fact] public void Sacred_Crest_Triggers_Hold()
    {
        if (!Active) return;
        var sacred = MakeEns("b-sacred", awe: 0.95, divinity: 0.95, warPressure: 0.0, tension: 0.0, fear: 0.0);
        var p = HeldBeatDeriver.Derive(sacred, D, E, N);
        p.IsHeldBeat.Should().BeTrue();
        p.DurationSeconds.Should().BeGreaterOrEqualTo(HeldBeatPrimitive.HoldThresholdSeconds);
        p.SacredSuspensionScore.Should().BeGreaterThan(0.5);
    }

    [Fact] public void War_Breaks_The_Hold()
    {
        if (!Active) return;
        var war = MakeEns("b-war", awe: 0.1, divinity: 0.1, warPressure: 0.95, tension: 0.9, fear: 0.9);
        var p = HeldBeatDeriver.Derive(war, D, E, N);
        p.IsHeldBeat.Should().BeFalse();
        p.DurationSeconds.Should().BeLessThan(HeldBeatPrimitive.HoldThresholdSeconds);
    }

    [Fact] public void Duration_Within_Ceiling()
    {
        if (!Active) return;
        // even maximally sacred input cannot exceed MaxDurationSeconds
        var max = MakeEns("b-max", awe: 1.0, divinity: 1.0, grief: 1.0, intimacy: 1.0, warPressure: 0.0, tension: 0.0, fear: 0.0);
        var p = HeldBeatDeriver.Derive(max, D, E, N);
        p.DurationSeconds.Should().BeLessOrEqualTo(HeldBeatPrimitive.MaxDurationSeconds);
        p.SacredSuspensionScore.Should().BeLessOrEqualTo(1.0);
    }

    [Fact] public void Tamper_IsHeldBeat_Breaks_Verify()
    {
        if (!Active) return;
        var sacred = MakeEns("b-tg", awe: 0.95, divinity: 0.95, warPressure: 0.0);
        var p = HeldBeatDeriver.Derive(sacred, D, E, N);
        var bad = p with { IsHeldBeat = !p.IsHeldBeat };
        HeldBeatDeriver.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Duration_Breaks_Verify()
    {
        if (!Active) return;
        var p = HeldBeatDeriver.Derive(MakeEns("b-td"), D, E, N);
        var bad = p with { DurationSeconds = p.DurationSeconds + 0.5 };
        HeldBeatDeriver.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var u = EnsEmotionalTensorSigner.Assemble("b-u", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => HeldBeatDeriver.Derive(u, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/tensor-unsigned*");
    }
}
