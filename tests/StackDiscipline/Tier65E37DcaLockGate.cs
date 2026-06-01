// Bharat Cinema OS · Tier 6.5 · E37 DCA lock gate.
// Env: RUN_TIER6_5_E37_DCA_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Dca.V1;
using Xunit;

namespace StackDiscipline.Tier65E37DcaLockGate;

public sealed class Tier65E37DcaLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_5_E37_DCA_LOCK") == "1";

    private static AttentionBeat Beat(long id, double intensity, double delta = 0.0) =>
        new(id, LokaAnchorId.Vrindavan, (int)LokaAnchorId.Vrindavan, intensity, delta);

    // ---- structural pins ----

    [Fact] public void Schema_Pinned()
    {
        CameraAttentionSchedule.SchemaTag.Should().Be("cinema.dca.camera.attention.schedule.v1");
        CameraAttentionSchedule.StateCount.Should().Be(9);
    }

    [Fact] public void Namespace_Pinned()
    {
        DcaAttentionScheduler.Ns.Should().Be("cinema.dca.camera.attention.schedule");
    }

    [Fact] public void State_Enum_Nine_Contiguous()
    {
        Enum.GetValues<CameraAttentionState>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 9));
    }

    [Fact] public void Bands_Strictly_Ordered()
    {
        (DcaAttentionScheduler.BandWide
            < DcaAttentionScheduler.BandMedium
                && DcaAttentionScheduler.BandMedium < DcaAttentionScheduler.BandClose
                && DcaAttentionScheduler.BandClose  < DcaAttentionScheduler.BandXClose).Should().BeTrue();
    }

    // ---- env-gated ----

    [Fact] public void Pick_State_Low_Intensity_Is_Wide()
    {
        if (!Active) return;
        DcaAttentionScheduler.PickState(0.10, 0.0).Should().Be(CameraAttentionState.WideEstablish);
    }

    [Fact] public void Pick_State_High_Intensity_Is_Insert()
    {
        if (!Active) return;
        DcaAttentionScheduler.PickState(0.95, 0.0).Should().Be(CameraAttentionState.Insert);
    }

    [Fact] public void Large_Delta_Forces_Crash_Push()
    {
        if (!Active) return;
        // Even with moderate intensity, |delta| ≥ 0.40 → CrashPush.
        DcaAttentionScheduler.PickState(0.30, 0.50).Should().Be(CameraAttentionState.CrashPush);
        DcaAttentionScheduler.PickState(0.30, -0.50).Should().Be(CameraAttentionState.CrashPush);
    }

    [Fact] public void Ascending_Mid_Delta_Tracks()
    {
        if (!Active) return;
        DcaAttentionScheduler.PickState(0.30, 0.30).Should().Be(CameraAttentionState.TrackingFollow);
        // Descending mid-delta NOT a tracking override.
        DcaAttentionScheduler.PickState(0.30, -0.30).Should().NotBe(CameraAttentionState.TrackingFollow);
    }

    [Fact] public void Hold_Is_Inversely_Monotonic_To_Intensity()
    {
        if (!Active) return;
        var holdLow  = DcaAttentionScheduler.ComputeHold(0.05);
        var holdHigh = DcaAttentionScheduler.ComputeHold(0.95);
        holdLow.Should().BeGreaterThan(holdHigh);
        holdLow.Should().BeLessOrEqualTo(AttentionCue.HoldMax);
        holdHigh.Should().BeGreaterOrEqualTo(AttentionCue.HoldMin);
    }

    [Fact] public void Schedule_Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var beats = new[]
        {
            Beat(0, 0.10, 0.0),
            Beat(1, 0.30, 0.10),
            Beat(2, 0.60, 0.50),  // crash
            Beat(3, 0.85, 0.30),  // tracking
            Beat(4, 0.95, 0.0),
        };
        var s = DcaAttentionScheduler.Schedule("F1", beats, D, E, N);
        DcaAttentionScheduler.Verify(s, E, N).Should().BeTrue();
        s.Cues[2].State.Should().Be(CameraAttentionState.CrashPush);
        s.Cues[3].State.Should().Be(CameraAttentionState.TrackingFollow);
    }

    [Fact] public void Beats_Sorted_By_Id()
    {
        if (!Active) return;
        var beats = new[] { Beat(5, 0.5), Beat(1, 0.5), Beat(3, 0.5) };
        var s = DcaAttentionScheduler.Schedule("F", beats, D, E, N);
        s.Cues.Select(c => c.BeatId).Should().Equal(new long[] { 1, 3, 5 });
    }

    [Fact] public void Duplicate_BeatId_Refused()
    {
        if (!Active) return;
        var beats = new[] { Beat(0, 0.5), Beat(0, 0.6) };
        Action act = () => DcaAttentionScheduler.Schedule("F", beats, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*beat-id-duplicate*");
    }

    [Fact] public void Intensity_OOR_Refused()
    {
        if (!Active) return;
        var beats = new[] { Beat(0, 1.5) };
        Action act = () => DcaAttentionScheduler.Schedule("F", beats, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
    }

    [Fact] public void Tamper_Cue_Breaks_Verify()
    {
        if (!Active) return;
        var s = DcaAttentionScheduler.Schedule("F", new[] { Beat(0, 0.10), Beat(1, 0.90) }, D, E, N);
        // Forge state inconsistent with intensity.
        var cues = s.Cues.ToList();
        cues[1] = cues[1] with { State = CameraAttentionState.WideEstablish, StateOrdinal = (int)CameraAttentionState.WideEstablish };
        var forged = s with { Cues = cues };
        DcaAttentionScheduler.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_50()
    {
        if (!Active) return;
        var beats = new[] { Beat(0, 0.10, 0.05), Beat(1, 0.45, 0.10), Beat(2, 0.80, 0.50) };
        var first = DcaAttentionScheduler.Schedule("F", beats, D, E, N);
        for (int i = 0; i < 50; i++)
        {
            var s = DcaAttentionScheduler.Schedule("F", beats, D, E, N);
            s.ScheduleHashBlake2bHex.Should().Be(first.ScheduleHashBlake2bHex);
        }
    }
}
