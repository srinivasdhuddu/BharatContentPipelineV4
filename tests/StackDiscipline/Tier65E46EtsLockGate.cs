// Bharat Cinema OS · Tier 6.5 · E46 ETS lock gate.
// Env: RUN_TIER6_5_E46_ETS_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ets.V1;
using Xunit;

namespace StackDiscipline.Tier65E46EtsLockGate;

public sealed class Tier65E46EtsLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_5_E46_ETS_LOCK") == "1";

    // ---- structural pins ----

    [Fact] public void Schema_Pinned()
    {
        EtsTimeline.SchemaTag.Should().Be("cinema.ets.timeline.v1");
        TimeScaleBand.ScaleMin.Should().Be(0.5);
        TimeScaleBand.ScaleMax.Should().Be(4.0);
    }

    [Fact] public void Namespace_Pinned()
    {
        EtsScalingEngine.Ns.Should().Be("cinema.ets.timeline");
    }

    [Fact] public void Scale_Bounded()
    {
        EtsScalingEngine.ScaleForIntensity(0.0).Should().Be(0.5);
        EtsScalingEngine.ScaleForIntensity(1.0).Should().Be(4.0);
    }

    // ---- env-gated ----

    [Fact] public void Scale_Monotone_NonDecreasing()
    {
        if (!Active) return;
        double prev = EtsScalingEngine.ScaleForIntensity(0.0);
        for (int i = 1; i <= 100; i++)
        {
            double s = EtsScalingEngine.ScaleForIntensity(i / 100.0);
            s.Should().BeGreaterOrEqualTo(prev);
            prev = s;
        }
    }

    [Fact] public void Scale_Knots_Sane()
    {
        if (!Active) return;
        EtsScalingEngine.ScaleForIntensity(0.20).Should().BeApproximately(1.0,  1e-9);
        EtsScalingEngine.ScaleForIntensity(0.85).Should().BeApproximately(2.5,  1e-9);
    }

    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var beats = new[]
        {
            (0L, 0.10, 1000.0),
            (1L, 0.50, 1500.0),
            (2L, 0.90, 2000.0),
        };
        var t = EtsScalingEngine.Compose("F1", beats, D, E, N);
        EtsScalingEngine.Verify(t, E, N).Should().BeTrue();
        t.Bands.Should().HaveCount(3);
        t.TotalDilatedMs.Should().BeGreaterThan(t.TotalWallclockMs);
    }

    [Fact] public void Duplicate_BeatId_Refused()
    {
        if (!Active) return;
        var beats = new[] { (0L, 0.5, 1000.0), (0L, 0.6, 500.0) };
        Action act = () => EtsScalingEngine.Compose("F", beats, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-id-duplicate*");
    }

    [Fact] public void Intensity_OOR_Refused()
    {
        if (!Active) return;
        var beats = new[] { (0L, 1.5, 1000.0) };
        Action act = () => EtsScalingEngine.Compose("F", beats, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
    }

    [Fact] public void Wallclock_OOR_Refused()
    {
        if (!Active) return;
        var beats = new[] { (0L, 0.5, 999_999.0) };
        Action act = () => EtsScalingEngine.Compose("F", beats, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*wallclock-oor*");
    }

    [Fact] public void Tamper_Scale_Breaks_Verify()
    {
        if (!Active) return;
        var t = EtsScalingEngine.Compose("F", new[] { (0L, 0.5, 1000.0), (1L, 0.6, 1000.0) }, D, E, N);
        var bands = t.Bands.ToList();
        bands[0] = bands[0] with { Scale = 1.0, DilatedScreenTimeMs = bands[0].WallclockMs * 1.0 };
        var forged = t with { Bands = bands };
        EtsScalingEngine.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_50()
    {
        if (!Active) return;
        var beats = new[] { (0L, 0.10, 1000.0), (1L, 0.50, 1500.0), (2L, 0.90, 2000.0) };
        var first = EtsScalingEngine.Compose("F", beats, D, E, N);
        for (int i = 0; i < 50; i++)
        {
            var t = EtsScalingEngine.Compose("F", beats, D, E, N);
            t.TimelineHashBlake2bHex.Should().Be(first.TimelineHashBlake2bHex);
        }
    }
}
