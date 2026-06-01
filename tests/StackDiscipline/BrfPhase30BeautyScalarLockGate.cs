// Bharat Cinema OS · Tier 5.6 · BRF Phase 30 lock gate.
//
// === BROTHER'S HIGHEST-VALUE PRIMITIVE — EXTRA RIGOUR ===
//
// Env: RUN_BRF_PHASE30_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase30LockGate;

public sealed class BrfPhase30BeautyScalarLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE30_LOCK") == "1";

    private static BeautyHarmonics H(double v, double a, double t, double f) => new(v, a, t, f);

    // ---- ungated structural pins ----

    [Fact] public void Schema_Pinned()
    {
        BeautyFrame.SchemaTag.Should().Be("cinema.world.brf.beauty.frame.v1");
        BeautyFrame.BeautyMin.Should().Be(0.0);
        BeautyFrame.BeautyMax.Should().Be(1.0);
        BeautyFrame.MinReasonTraceCount.Should().Be(4);
    }

    [Fact] public void Namespaces_Pinned()
    {
        BeautyKernel     .Ns.Should().Be("cinema.world.brf.beauty");
        BeautyFrameSigner.Ns.Should().Be("cinema.world.brf.beauty.frame");
    }

    // ---- env-gated facts ----

    [Fact] public void GeometricMean_All_Equal_Equals_Value()
    {
        if (!Active) return;
        BeautyKernel.ComputeBeauty(H(0.5, 0.5, 0.5, 0.5)).Should().BeApproximately(0.5, 1e-9);
        BeautyKernel.ComputeBeauty(H(1.0, 1.0, 1.0, 1.0)).Should().BeApproximately(1.0, 1e-9);
    }

    [Fact] public void Any_Zero_Harmonic_Kills_Beauty_To_Zero()
    {
        if (!Active) return;
        BeautyKernel.ComputeBeauty(H(0.0, 1.0, 1.0, 1.0)).Should().Be(0.0);
        BeautyKernel.ComputeBeauty(H(1.0, 0.0, 1.0, 1.0)).Should().Be(0.0);
        BeautyKernel.ComputeBeauty(H(1.0, 1.0, 0.0, 1.0)).Should().Be(0.0);
        BeautyKernel.ComputeBeauty(H(1.0, 1.0, 1.0, 0.0)).Should().Be(0.0);
    }

    [Fact] public void Harmonic_OutOfRange_Refused()
    {
        if (!Active) return;
        Action act = () => BeautyKernel.ComputeBeauty(H(1.5, 0.5, 0.5, 0.5));
        act.Should().Throw<InvalidOperationException>().WithMessage("*HVisual-oor*");
    }

    [Fact] public void NaN_Or_Inf_Harmonic_Refused()
    {
        if (!Active) return;
        Action act = () => BeautyKernel.ComputeBeauty(H(double.NaN, 0.5, 0.5, 0.5));
        act.Should().Throw<InvalidOperationException>().WithMessage("*not-finite*");
    }

    [Fact] public void Mint_RoundTrip_Verify()
    {
        if (!Active) return;
        var f = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional,
            H(0.85, 0.80, 0.75, 0.90), D, E, N);
        BeautyFrameSigner.Verify(f, E, N).Should().BeTrue();
        f.BeautyFrameScore.Should().BeApproximately(Math.Pow(0.85 * 0.80 * 0.75 * 0.90, 0.25), 1e-9);
    }

    [Fact] public void Deterministic_Replay_500_Reruns_Identical()
    {
        if (!Active) return;
        var first = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional,
            H(0.85, 0.80, 0.75, 0.90), D, E, N);
        for (int i = 0; i < 500; i++)
        {
            var f = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional,
                H(0.85, 0.80, 0.75, 0.90), D, E, N);
            f.FrameHashBlake2bHex.Should().Be(first.FrameHashBlake2bHex, $"iter {i}");
        }
    }

    [Fact] public void Counterfactual_Mute_Audio_Drops_Beauty_To_Zero()
    {
        if (!Active) return;
        var lit  = BeautyFrameSigner.Mint("frm-x", LokaAnchorId.Lanka, GenreId.Action, H(0.9, 0.9, 0.9, 0.9), D, E, N);
        var mute = BeautyFrameSigner.Mint("frm-x", LokaAnchorId.Lanka, GenreId.Action, H(0.9, 0.0, 0.9, 0.9), D, E, N);
        lit.BeautyFrameScore .Should().BeGreaterThan(0.5);
        mute.BeautyFrameScore.Should().Be(0.0);
        mute.ReasonTrace.Should().Contain(r => r.Contains("killed-by=H_a"));
    }

    [Fact] public void Tamper_BeautyScore_BreaksVerify()
    {
        if (!Active) return;
        var f = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional, H(0.6, 0.6, 0.6, 0.6), D, E, N);
        var bad = f with { BeautyFrameScore = 0.9 };
        BeautyFrameSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Harmonic_BreaksVerify()
    {
        if (!Active) return;
        var f = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional, H(0.6, 0.6, 0.6, 0.6), D, E, N);
        var badH = new BeautyHarmonics(0.9, 0.6, 0.6, 0.6);
        var bad  = f with { Harmonics = badH };
        BeautyFrameSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void ReasonTrace_Lists_All_Four_Harmonics_Plus_Beauty()
    {
        if (!Active) return;
        var f = BeautyFrameSigner.Mint("frm-001", LokaAnchorId.Vrindavan, GenreId.Devotional, H(0.6, 0.7, 0.5, 0.4), D, E, N);
        f.ReasonTrace.Should().Contain(r => r.StartsWith("cinema.world.brf.beauty.frame/H_v="));
        f.ReasonTrace.Should().Contain(r => r.StartsWith("cinema.world.brf.beauty.frame/H_a="));
        f.ReasonTrace.Should().Contain(r => r.StartsWith("cinema.world.brf.beauty.frame/H_t="));
        f.ReasonTrace.Should().Contain(r => r.StartsWith("cinema.world.brf.beauty.frame/H_f="));
        f.ReasonTrace.Should().Contain(r => r.StartsWith("cinema.world.brf.beauty.frame/beauty="));
    }

    [Fact] public void FrameId_Blank_Refused()
    {
        if (!Active) return;
        Action act = () => BeautyFrameSigner.Mint("", LokaAnchorId.Vrindavan, GenreId.Devotional, H(0.5, 0.5, 0.5, 0.5), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-id-blank*");
    }

    [Fact] public void Top_Quartile_Average_Higher_Than_Bottom_Quartile()
    {
        if (!Active) return;
        var rnd = new[]
        {
            H(0.95, 0.95, 0.95, 0.95),  // top
            H(0.90, 0.90, 0.90, 0.90),
            H(0.85, 0.85, 0.85, 0.85),
            H(0.80, 0.80, 0.80, 0.80),
            H(0.40, 0.40, 0.40, 0.40),
            H(0.30, 0.30, 0.30, 0.30),
            H(0.20, 0.20, 0.20, 0.20),
            H(0.10, 0.10, 0.10, 0.10),  // bottom
        };
        var frames = rnd.Select((h, i) =>
            BeautyFrameSigner.Mint($"f-{i}", LokaAnchorId.Vrindavan, GenreId.Devotional, h, D, E, N)).ToList();
        var sorted = frames.OrderByDescending(f => f.BeautyFrameScore).ToList();
        var topQ   = sorted.Take(2).Select(f => f.BeautyFrameScore).Average();
        var botQ   = sorted.TakeLast(2).Select(f => f.BeautyFrameScore).Average();
        topQ.Should().BeGreaterThan(botQ * 2.0, "top quartile beauty must dominate bottom — required by Phase 32 audience-coupling pre-condition");
    }

    [Fact] public void Film1_Average_GE_0_65_Possible_With_Good_Harmonics()
    {
        if (!Active) return;
        var frames = Enumerable.Range(0, 30).Select(i =>
            BeautyFrameSigner.Mint($"film1-{i}", LokaAnchorId.Vrindavan, GenreId.Devotional,
                H(0.75 + 0.001 * i, 0.72 + 0.001 * i, 0.78 + 0.001 * i, 0.80 + 0.001 * i), D, E, N)).ToList();
        var avg = BeautyFrameSigner.AverageBeauty(frames);
        avg.Should().BeGreaterThan(0.65, "Phase 32 Film#1 average target");
    }

    [Fact] public void Film1_Average_With_One_Killed_Harmonic_Drops_Sharply()
    {
        if (!Active) return;
        var frames = Enumerable.Range(0, 30).Select(i =>
        {
            var killAudio = i % 3 == 0;
            return BeautyFrameSigner.Mint($"film1-{i}", LokaAnchorId.Vrindavan, GenreId.Devotional,
                H(0.80, killAudio ? 0.0 : 0.80, 0.80, 0.80), D, E, N);
        }).ToList();
        BeautyFrameSigner.AverageBeauty(frames).Should().BeLessThan(0.65,
            "if 1/3 frames have a zeroed harmonic, average must drop below the Film#1 target");
    }
}
