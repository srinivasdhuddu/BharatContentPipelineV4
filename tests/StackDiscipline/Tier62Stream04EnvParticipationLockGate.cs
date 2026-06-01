// Bharat Cinema OS · Tier 6.2 / Stream 04 — EnvironmentParticipation lock gate.
// Env: RUN_TIER6_2_STREAM04_ENV_LOCK=1

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Env.V1;
using Xunit;

namespace StackDiscipline.Tier62Stream04EnvParticipationLockGate;

public sealed class Tier62Stream04EnvParticipationLockGate
{
    private const string Ns = "runtime.env.v1.participation";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_2_STREAM04_ENV_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    // ── ungated ───────────────────────────────────────────────────
    [Fact] public void Schema_Pinned() => EnvironmentDelta.SchemaTag.Should().Be("runtime.env.v1.participation.v1");
    [Fact] public void Ns_Pinned()     => EnvironmentParticipation.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format() => EnvironmentParticipation.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Parameter_Count_Five() => EnvironmentDelta.ParameterCount.Should().Be(5);
    [Fact] public void Fog_Ceiling_Matches_Acpbr() => EnvironmentDelta.FogMax.Should().Be(0.025);

    // ── env-gated ─────────────────────────────────────────────────
    [Fact] public void Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var d = EnvironmentParticipation.Derive(MakeEns("b1"), 42L, D, E, N);
        EnvironmentParticipation.Verify(d, E, N).Should().BeTrue();
        d.ReasonTrace.Should().HaveCountGreaterOrEqualTo(3);
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var t = MakeEns("b-det", warPressure: 0.7, hope: 0.6);
        var a = EnvironmentParticipation.Derive(t, 99L, D, E, N);
        var b = EnvironmentParticipation.Derive(t, 99L, D, E, N);
        a.DeltaHashBlake2b.Should().Be(b.DeltaHashBlake2b);
        a.WindVectorXMps.Should().Be(b.WindVectorXMps);
    }

    [Fact] public void Seed_Differs_Wind_Direction_Differs()
    {
        if (!Active) return;
        var t = MakeEns("b-sd", warPressure: 0.5);
        var a = EnvironmentParticipation.Derive(t, 1L, D, E, N);
        var b = EnvironmentParticipation.Derive(t, 2L, D, E, N);
        // direction must differ; magnitude same since seed only steers direction
        (a.WindVectorXMps == b.WindVectorXMps && a.WindVectorYMps == b.WindVectorYMps && a.WindVectorZMps == b.WindVectorZMps)
            .Should().BeFalse("different seed must produce different wind direction");
    }

    [Fact] public void War_Increases_Wind_Magnitude()
    {
        if (!Active) return;
        var calm = MakeEns("b-c", warPressure: 0.0, tension: 0.0, hope: 0.0);
        var war  = MakeEns("b-w", warPressure: 0.95, tension: 0.9, hope: 0.0);
        var dc = EnvironmentParticipation.Derive(calm, 7L, D, E, N);
        var dw = EnvironmentParticipation.Derive(war, 7L, D, E, N);
        double mc = Math.Sqrt(dc.WindVectorXMps*dc.WindVectorXMps + dc.WindVectorYMps*dc.WindVectorYMps + dc.WindVectorZMps*dc.WindVectorZMps);
        double mw = Math.Sqrt(dw.WindVectorXMps*dw.WindVectorXMps + dw.WindVectorYMps*dw.WindVectorYMps + dw.WindVectorZMps*dw.WindVectorZMps);
        mw.Should().BeGreaterThan(mc);
    }

    [Fact] public void Grief_Slows_River_Hope_Speeds_It()
    {
        if (!Active) return;
        var grief = MakeEns("b-g", grief: 0.95, hope: 0.0);
        var hope  = MakeEns("b-h", grief: 0.0, hope: 0.95);
        var dg = EnvironmentParticipation.Derive(grief, 5L, D, E, N);
        var dh = EnvironmentParticipation.Derive(hope, 5L, D, E, N);
        dg.RiverSpeedMps.Should().BeLessThan(dh.RiverSpeedMps);
    }

    [Fact] public void Grief_Droops_Banner()
    {
        if (!Active) return;
        var resolve = MakeEns("b-r", tension: 0.8, awe: 0.5, grief: 0.0);
        var sorrow  = MakeEns("b-s", tension: 0.0, awe: 0.0, grief: 0.95);
        var dr = EnvironmentParticipation.Derive(resolve, 5L, D, E, N);
        var ds = EnvironmentParticipation.Derive(sorrow, 5L, D, E, N);
        dr.BannerAmplitudeMeters.Should().BeGreaterThan(ds.BannerAmplitudeMeters);
    }

    [Fact] public void Fog_Within_Ceiling()
    {
        if (!Active) return;
        var max = MakeEns("b-fog", warPressure: 1.0, fear: 1.0, grief: 1.0, divinity: 0.0, awe: 0.0);
        var d = EnvironmentParticipation.Derive(max, 5L, D, E, N);
        d.FogDensity.Should().BeLessOrEqualTo(EnvironmentDelta.FogMax);
        d.FogDensity.Should().BeGreaterThan(0.0);
    }

    [Fact] public void Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var d = EnvironmentParticipation.Derive(MakeEns("b-t"), 5L, D, E, N);
        var bad = d with { ParticleRatePerSec = d.ParticleRatePerSec + 100.0 };
        EnvironmentParticipation.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var u = EnsEmotionalTensorSigner.Assemble("b-u", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => EnvironmentParticipation.Derive(u, 5L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/tensor-unsigned*");
    }

    [Fact] public void Negative_Seed_Refused()
    {
        if (!Active) return;
        var act = () => EnvironmentParticipation.Derive(MakeEns("b-x"), -1L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/seed-negative*");
    }
}
