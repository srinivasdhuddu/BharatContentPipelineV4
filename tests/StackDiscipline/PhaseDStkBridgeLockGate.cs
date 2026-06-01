// Bharat Cinema OS - Phase D5.3 - STK native bridge lock gate.
//
// Pins the deterministic CONTRACT of:
//
//   - SharedLibrary.Intelligence.Bse.Native.V1.PcmTolerance
//     (sample-by-sample 16-bit LE PCM comparison primitive); and
//   - SharedLibrary.Intelligence.Bse.Native.V1.StkNativeBridge
//     (P/Invoke shim's argument-validation surface — the native
//     library itself is NOT required to land for this gate to
//     pass; the Live test PhaseDStkBridgeLiveTests exercises the
//     real `stk_bridge.dll` under RUN_REAL_STK=1).
//
// Falsifying tests:
//
//   - Ns + namespace pinned;
//   - Compare(reference, reference) → zero deltas, zero mismatch,
//     identical hashes;
//   - Single-byte tamper → MaxAbsDelta>0, MismatchRatio>0, hashes
//     differ;
//   - Length mismatch / odd-length / null → namespaced reason;
//   - IsWithin true for identical, false at any threshold breach;
//   - Self-tolerance against actual D5.1 (KarplusStrong) PCM ≡ 0;
//   - Self-tolerance against actual D5.2 (BandedWaveguide) PCM ≡ 0;
//   - Cross-instrument (KS string vs BB drum at matched length)
//     yields MaxAbsDelta > 0 (proves the primitive is not a no-op);
//   - StkNativeBridge.SynthPlucked refuses malformed args BEFORE
//     hitting the native boundary (we get namespaced reason
//     instead of DllNotFoundException);
//   - StkNativeBridge.IsNativeAvailable() returns false when the
//     `stk_bridge` shared lib is absent (honest pre-D5.5 state).
//
// Env flag = "RUN_PHASE_D_STK_BRIDGE_LOCK".
// Reason-trace Ns = "phase-d.stk-bridge.lock".

namespace StackDiscipline.PhaseD;

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.Native.V1;
using SharedLibrary.Intelligence.Bse.V1;
using Xunit;

public sealed class PhaseDStkBridgeLockGate
{
    public const string Ns      = "phase-d.stk-bridge.lock";
    public const string EnvFlag = "RUN_PHASE_D_STK_BRIDGE_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // Shared fixture: a deterministic KarplusStrong PCM stream.
    private static byte[] RefPlucked() =>
        KarplusStrongStringKernel.Synth("sitar", 261.6256, 0.25, 48000, 0.996, 4242L);

    private static byte[] RefBanded() =>
        BandedWaveguideBarKernel.Synth("tabla", 146.8324, 0.25, 48000, 4242L);
        // 0.25s @ 48k = 12000 samples — matches RefPlucked length so
        // cross-instrument compare is length-legal.

    // -------------------- G-PHD5_3-1 : Ns + namespaces -------------
    [Fact]
    public void G_PHD5_3_1_namespaces_pinned_verbatim()
    {
        if (!Active) return;
        PcmTolerance.Ns.Should().Be("rcos.bse.native.pcm-tolerance");
        StkNativeBridge.Ns.Should().Be("rcos.bse.native.stk");
        StkNativeBridge.LibraryName.Should().Be("stk_bridge");
    }

    // -------------------- G-PHD5_3-2 : self-tolerance is zero ------
    [Fact]
    public void G_PHD5_3_2_compare_reference_to_itself_yields_zero_delta()
    {
        if (!Active) return;
        var pcm = RefPlucked();
        var r = PcmTolerance.Compare(pcm, pcm);

        r.SampleCount.Should().Be(pcm.Length / 2);
        r.MaxAbsDeltaInt16.Should().Be(0, $"{Ns}|self-tolerance-nonzero");
        r.MeanAbsDeltaDouble.Should().Be(0.0);
        r.MismatchRatio.Should().Be(0.0);
        r.ReferenceHashBlake2b.Should().Be(r.CandidateHashBlake2b);
    }

    // -------------------- G-PHD5_3-3 : single-byte tamper detected -
    [Fact]
    public void G_PHD5_3_3_single_byte_tamper_breaks_tolerance()
    {
        if (!Active) return;
        var pcm = RefPlucked();
        var tampered = (byte[])pcm.Clone();
        tampered[0] ^= 0xFF;

        var r = PcmTolerance.Compare(pcm, tampered);
        r.MaxAbsDeltaInt16.Should().BeGreaterThan(0);
        r.MismatchRatio.Should().BeGreaterThan(0.0);
        r.ReferenceHashBlake2b.Should().NotBe(r.CandidateHashBlake2b);
    }

    // -------------------- G-PHD5_3-4 : malformed args refused ------
    [Fact]
    public void G_PHD5_3_4_compare_refuses_malformed_inputs()
    {
        if (!Active) return;

        FluentActions.Invoking(() => PcmTolerance.Compare(null!, new byte[2]))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.pcm-tolerance*reference-null*");

        FluentActions.Invoking(() => PcmTolerance.Compare(new byte[2], null!))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.pcm-tolerance*candidate-null*");

        FluentActions.Invoking(() => PcmTolerance.Compare(new byte[3], new byte[3]))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.pcm-tolerance*reference-odd-length*3*");

        FluentActions.Invoking(() => PcmTolerance.Compare(new byte[4], new byte[3]))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.pcm-tolerance*candidate-odd-length*3*");

        FluentActions.Invoking(() => PcmTolerance.Compare(new byte[4], new byte[6]))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.pcm-tolerance*length-mismatch*ref=4*cand=6*");
    }

    // -------------------- G-PHD5_3-5 : IsWithin gate ---------------
    [Fact]
    public void G_PHD5_3_5_IsWithin_passes_identical_and_fails_on_breach()
    {
        if (!Active) return;
        var pcm = RefPlucked();
        var rIdentical = PcmTolerance.Compare(pcm, pcm);
        PcmTolerance.IsWithin(rIdentical, maxAbsDeltaInt16: 0, maxMeanAbsDelta: 0.0, maxMismatchRatio: 0.0)
            .Should().BeTrue();

        var tampered = (byte[])pcm.Clone();
        for (int i = 0; i < 200; i += 2) tampered[i] ^= 0x01; // small but real perturbation
        var rTampered = PcmTolerance.Compare(pcm, tampered);

        // Should breach mismatch ratio of zero.
        PcmTolerance.IsWithin(rTampered, maxAbsDeltaInt16: 1024, maxMeanAbsDelta: 1024.0, maxMismatchRatio: 0.0)
            .Should().BeFalse();

        // But should pass loose thresholds.
        PcmTolerance.IsWithin(rTampered, maxAbsDeltaInt16: 1024, maxMeanAbsDelta: 1024.0, maxMismatchRatio: 1.0)
            .Should().BeTrue();
    }

    // -------------------- G-PHD5_3-6 : D5.1 self-tolerance ----------
    [Fact]
    public void G_PHD5_3_6_D5_1_karplus_strong_self_tolerance_is_zero()
    {
        if (!Active) return;
        var a = KarplusStrongStringKernel.Synth("sitar", 261.6256, 0.25, 48000, 0.996, 4242L);
        var b = KarplusStrongStringKernel.Synth("sitar", 261.6256, 0.25, 48000, 0.996, 4242L);
        var r = PcmTolerance.Compare(a, b);
        r.MaxAbsDeltaInt16.Should().Be(0);
        r.MismatchRatio.Should().Be(0.0);
    }

    // -------------------- G-PHD5_3-7 : D5.2 self-tolerance ----------
    [Fact]
    public void G_PHD5_3_7_D5_2_banded_bar_self_tolerance_is_zero()
    {
        if (!Active) return;
        var a = BandedWaveguideBarKernel.Synth("mridangam", 146.8324, 0.40, 48000, 4242L);
        var b = BandedWaveguideBarKernel.Synth("mridangam", 146.8324, 0.40, 48000, 4242L);
        var r = PcmTolerance.Compare(a, b);
        r.MaxAbsDeltaInt16.Should().Be(0);
        r.MismatchRatio.Should().Be(0.0);
    }

    // -------------------- G-PHD5_3-8 : cross-instrument not no-op --
    [Fact]
    public void G_PHD5_3_8_string_vs_drum_at_matched_length_has_real_delta()
    {
        if (!Active) return;
        var ks = RefPlucked();
        var bb = RefBanded();
        ks.Length.Should().Be(bb.Length, $"{Ns}|fixture-length-mismatch");
        var r = PcmTolerance.Compare(ks, bb);
        r.MaxAbsDeltaInt16.Should().BeGreaterThan(0);
        r.MismatchRatio.Should().BeGreaterThan(0.5,
            $"{Ns}|cross-instrument-too-similar|ratio={r.MismatchRatio}");
    }

    // -------------------- G-PHD5_3-9 : bridge validates pre-native --
    [Fact]
    public void G_PHD5_3_9_StkNativeBridge_refuses_malformed_args_before_native()
    {
        if (!Active) return;

        FluentActions.Invoking(() =>
                StkNativeBridge.SynthPlucked("", 440.0, 0.1, 48000, 0.996, 4242L))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.stk*instrument-tag-empty*");

        FluentActions.Invoking(() =>
                StkNativeBridge.SynthPlucked("sitar", double.NaN, 0.1, 48000, 0.996, 4242L))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.stk*fundamental-non-positive*");

        FluentActions.Invoking(() =>
                StkNativeBridge.SynthBanded("tabla", 146.8, -1.0, 48000, 4242L))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.stk*duration-non-positive*");

        FluentActions.Invoking(() =>
                StkNativeBridge.SynthBanded("tabla", 146.8, 0.1, 0, 4242L))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.native.stk*sample-rate-non-positive*");
    }

    // -------------------- G-PHD5_3-10 : honest pre-D5.5 state ------
    [Fact]
    public void G_PHD5_3_10_IsNativeAvailable_honest_state_pre_D5_5()
    {
        if (!Active) return;
        // Pre-D5.5: stk_bridge native lib has NOT been built yet.
        // IsNativeAvailable() MUST honestly report false.
        // Once D5.5 ships the native lib, this gate's expectation will
        // flip — that flip is itself a falsifying witness that D5.5
        // actually changed the runtime contract (not just paperwork).
        StkNativeBridge.IsNativeAvailable().Should().BeFalse(
            $"{Ns}|pre-D5.5-native-must-be-absent");
    }
}
