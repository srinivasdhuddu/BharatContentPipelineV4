// Bharat Cinema OS · CLAIM-04 walk-cycle / Foot-IK substrate lock gate.
//
// Falsifies the WalkCycleKernel charter shape so CLAIM-04 of
// BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md is reproducible on disk:
//
//   - 60-frame walk cycle (24 fps, ≥ 60 frames).
//   - Ankle-Z (we use the RootZ bob as the substrate proxy until a
//     real Blender ankle-IK rig is wired) variance < ε during the
//     contact phase.
//   - Root-motion forward translation (RootY) accumulates monotonically
//     along the walk vector when Intent == WalkToward.
//   - StandWitness yields zero forward motion (planted actor).
//   - Determinism: same (proportions, beat, seed) -> byte-identical
//     canonical JSON across invocations.
//
// 12 facts. 2 ungated structural pins (G-WCK-1/2). Rest gated on
// RUN_WALK_CYCLE_KERNEL_LOCK=1.
//
// Reason-trace Ns = "pperf.walk.lock".

namespace StackDiscipline.PperfWalk;

using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pperf.V1;
using Xunit;

public sealed class WalkCycleKernelLockGate
{
    public const string Ns      = "pperf.walk.lock";
    public const string EnvFlag = "RUN_WALK_CYCLE_KERNEL_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // 1.78 m reference humanoid; same seed for determinism + stride math.
    private static HumanoidProportions Prop() => HumanoidProportionsKernel.Derive(42L);

    // ─── G-WCK-1 (ungated): pins ────────────────────────────────────
    [Fact]
    public void G_WCK_1_pins()
    {
        EnvFlag.Should().Be("RUN_WALK_CYCLE_KERNEL_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("pperf.walk.lock", Reason("ns-renamed"));
        WalkCycleKernel.Ns.Should().Be("rcos.pperf.walk", Reason("kernel-ns-renamed"));
        BeatTensor.Ns.Should().Be("rcos.pperf.beat", Reason("beat-ns-renamed"));
    }

    // ─── G-WCK-2 (ungated): BeatIntent enum invariants ──────────────
    [Fact]
    public void G_WCK_2_beat_intent_enum_pinned()
    {
        ((int)BeatIntent.StandWitness).Should().Be(1, Reason("stand-witness-int-drift"));
        ((int)BeatIntent.WalkToward)  .Should().Be(2, Reason("walk-toward-int-drift"));
        ((int)BeatIntent.FightStance) .Should().Be(3, Reason("fight-stance-int-drift"));
    }

    // ─── G-WCK-3: 60-frame budget honoured ──────────────────────────
    [Fact]
    public void G_WCK_3_sixty_frame_budget()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 42L, frameCount: 60);
        frames.Count.Should().Be(60, Reason("frame-count-drift"));
        frames[0].Frame.Should().Be(0, Reason("first-frame-not-zero"));
        frames[^1].Frame.Should().Be(59, Reason("last-frame-not-59"));
    }

    // ─── G-WCK-4: WalkToward -> monotonic forward translation ───────
    [Fact]
    public void G_WCK_4_walk_toward_monotonic_root_y()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.6, 0.0);
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 7L, frameCount: 60);

        for (int i = 1; i < frames.Count; i++)
        {
            (frames[i].RootY >= frames[i - 1].RootY - 1e-12).Should().BeTrue(
                Reason($"root-y-non-monotonic-at-frame-{i}"));
        }
        // Net forward displacement must be > 0 (sanity floor).
        frames[^1].RootY.Should().BeGreaterThan(0.5, Reason("walk-net-forward-too-small"));
    }

    // ─── G-WCK-5: StandWitness -> zero forward motion ───────────────
    [Fact]
    public void G_WCK_5_stand_witness_planted()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.StandWitness, 0.9, 0.0);
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 7L, frameCount: 60);
        foreach (var f in frames)
            f.RootY.Should().Be(0.0, Reason("stand-witness-leaked-motion"));
    }

    // ─── G-WCK-6: ankle-Z (RootZ bob proxy) variance bounded ────────
    [Fact]
    public void G_WCK_6_ankle_z_variance_bounded()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 11L, frameCount: 60);

        // Bob amplitude is hard-bounded to 0.02 m in the kernel; any
        // drift (e.g. someone re-scaling) must trip this gate.
        var zMin = frames.Min(f => f.RootZ);
        var zMax = frames.Max(f => f.RootZ);
        (zMax - zMin).Should().BeLessThan(0.05,
            Reason($"ankle-z-bob-range-too-large:{zMax - zMin:F4}"));
        zMin.Should().BeGreaterOrEqualTo(0.0, Reason("ankle-z-below-ground"));
    }

    // ─── G-WCK-7: determinism — same seed -> byte-identical JSON ────
    [Fact]
    public void G_WCK_7_deterministic_canonical_json()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.25);
        var a = WalkCycleKernel.Derive(Prop(), beat, seed: 42L, frameCount: 48);
        var b = WalkCycleKernel.Derive(Prop(), beat, seed: 42L, frameCount: 48);
        var ja = WalkCycleKernel.CanonicalJson(a);
        var jb = WalkCycleKernel.CanonicalJson(b);
        ja.Should().Be(jb, Reason("walk-cycle-non-deterministic"));
    }

    // ─── G-WCK-8: different seeds -> different JSON ─────────────────
    [Fact]
    public void G_WCK_8_seed_sensitivity()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var ja = WalkCycleKernel.CanonicalJson(
            WalkCycleKernel.Derive(Prop(), beat, seed: 1L, frameCount: 24));
        var jb = WalkCycleKernel.CanonicalJson(
            WalkCycleKernel.Derive(Prop(), beat, seed: 2L, frameCount: 24));
        ja.Should().NotBe(jb, Reason("walk-cycle-seed-not-mixed-in"));
    }

    // ─── G-WCK-9: stride amplitude bounded by kernel formula ────────
    [Fact]
    public void G_WCK_9_stride_amplitude_bounded()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 1.0, 0.0); // max intensity
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 3L, frameCount: 60);
        // Kernel: strideAmpRad = 0.35 + clamp(intensity)*0.25 -> max 0.60.
        var maxAbsThigh = frames.Max(f => Math.Max(Math.Abs(f.LeftThighRotX), Math.Abs(f.RightThighRotX)));
        maxAbsThigh.Should().BeLessThan(0.65, Reason($"thigh-amp-out-of-budget:{maxAbsThigh:F3}"));
        maxAbsThigh.Should().BeGreaterThan(0.30, Reason($"thigh-amp-too-small:{maxAbsThigh:F3}"));
    }

    // ─── G-WCK-10: left/right thighs are anti-phase ─────────────────
    [Fact]
    public void G_WCK_10_left_right_anti_phase()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var frames = WalkCycleKernel.Derive(Prop(), beat, seed: 5L, frameCount: 60);
        // Sin(θ) + Sin(θ + π) === 0 algebraically; allow tiny numerical slop.
        foreach (var f in frames)
        {
            Math.Abs(f.LeftThighRotX + f.RightThighRotX).Should().BeLessThan(1e-9,
                Reason($"thighs-not-anti-phase-frame-{f.Frame}"));
        }
    }

    // ─── G-WCK-11: frameCount<2 rejected ────────────────────────────
    [Fact]
    public void G_WCK_11_min_frame_count_enforced()
    {
        if (!Active) return;
        var beat = new BeatTensor(BeatIntent.WalkToward, 0.5, 0.0);
        var act = () => WalkCycleKernel.Derive(Prop(), beat, seed: 0L, frameCount: 1);
        act.Should().Throw<ArgumentOutOfRangeException>(Reason("frame-count-1-accepted"));
    }

    // ─── G-WCK-12: walk speed scales with intensity (claim-04 contract) ──
    [Fact]
    public void G_WCK_12_speed_scales_with_intensity()
    {
        if (!Active) return;
        var beatLow  = new BeatTensor(BeatIntent.WalkToward, 0.0, 0.0);
        var beatHigh = new BeatTensor(BeatIntent.WalkToward, 1.0, 0.0);
        var fLow  = WalkCycleKernel.Derive(Prop(), beatLow,  seed: 9L, frameCount: 48);
        var fHigh = WalkCycleKernel.Derive(Prop(), beatHigh, seed: 9L, frameCount: 48);
        fHigh[^1].RootY.Should().BeGreaterThan(fLow[^1].RootY,
            Reason("intensity-1-not-faster-than-intensity-0"));
    }
}
