// Bharat Cinema OS - Phase D5.2 - Banded-waveguide bar/membrane gate.
//
// Pins the deterministic CONTRACT of BandedWaveguideBarKernel
// (tabla / mridangam):
//
//   - Ns + schema verbatim;
//   - SR×duration sample-count math;
//   - ModeCount matches frozen preset bank (tabla=5, mridangam=5);
//   - byte-identical replay across calls;
//   - changing any axis of (instrument, f0, duration, SR, seed)
//     changes the PCM hash;
//   - tabla vs mridangam at SAME (f0, dur, SR, seed) produce
//     different PCM hashes (presets matter);
//   - bytes ↔ receipt cryptographic binding;
//   - VerifyBytes refuses on length + content mismatch;
//   - signed receipt Verify roundtrip + unsigned refused;
//   - tamper refusal on every signed axis;
//   - malformed args refused with namespaced reason
//     (empty/unknown instrument, NaN/sub-min f0, sub-min dur,
//     sub-min SR);
//   - non-trivial output (drum actually strikes).
//
// Env flag = "RUN_PHASE_D_BANDED_BAR_LOCK".
// Reason-trace Ns = "phase-d.banded-bar.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Buffers.Binary;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

public sealed class PhaseDBandedBarLockGate
{
    public const string Ns      = "phase-d.banded-bar.lock";
    public const string EnvFlag = "RUN_PHASE_D_BANDED_BAR_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Frozen witness fixtures.
    private const string Instrument      = "tabla";
    private const double F0              = 146.8324;   // D3-ish (typical tabla baya stretch range)
    private const double DurationSeconds = 0.40;
    private const int    SampleRateHz    = 48000;
    private const long   Seed            = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // -------------------- G-PHD5_2-1 : Ns + schema -----------------
    [Fact]
    public void G_PHD5_2_1_ns_and_schema_pinned_verbatim()
    {
        if (!Active) return;
        BandedWaveguideBarKernel.Ns.Should().Be("rcos.bse.banded.bar");
        BandedBarSample.SchemaTag.Should().Be("rcos.bse.banded.bar.v1");
        BandedWaveguideBarKernel.DefaultSampleRateHz.Should().Be(48000);
        BandedWaveguideBarKernel.ModeCountFor("tabla").Should().Be(5);
        BandedWaveguideBarKernel.ModeCountFor("mridangam").Should().Be(5);
    }

    // -------------------- G-PHD5_2-2 : sample-count math -----------
    [Fact]
    public void G_PHD5_2_2_sample_count_equals_round_SR_times_duration()
    {
        if (!Active) return;
        var pcm = BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        int expected = (int)Math.Round(SampleRateHz * DurationSeconds, MidpointRounding.AwayFromZero);
        (pcm.Length / 2).Should().Be(expected);
        pcm.Length.Should().Be(expected * 2);
    }

    // -------------------- G-PHD5_2-3 : byte-identical replay -------
    [Fact]
    public void G_PHD5_2_3_byte_identical_replay_for_same_inputs()
    {
        if (!Active) return;
        var a = BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        var b = BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        a.Should().Equal(b);
        var ha = Convert.ToHexString(Blake2bHash.Hash(a, 32).Digest);
        var hb = Convert.ToHexString(Blake2bHash.Hash(b, 32).Digest);
        ha.Should().Be(hb);
    }

    // -------------------- G-PHD5_2-4 : every axis changes hash -----
    [Fact]
    public void G_PHD5_2_4_changing_any_synth_axis_changes_pcm_hash()
    {
        if (!Active) return;
        string H(byte[] b) => Convert.ToHexString(Blake2bHash.Hash(b, 32).Digest);
        var baseline = H(BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, SampleRateHz, Seed));

        H(BandedWaveguideBarKernel.Synth("mridangam", F0,         DurationSeconds, SampleRateHz, Seed)).Should().NotBe(baseline);
        H(BandedWaveguideBarKernel.Synth(Instrument,  F0 + 1.0,   DurationSeconds, SampleRateHz, Seed)).Should().NotBe(baseline);
        H(BandedWaveguideBarKernel.Synth(Instrument,  F0,         DurationSeconds + 0.01, SampleRateHz, Seed)).Should().NotBe(baseline);
        H(BandedWaveguideBarKernel.Synth(Instrument,  F0,         DurationSeconds, 44100,       Seed)).Should().NotBe(baseline);
        H(BandedWaveguideBarKernel.Synth(Instrument,  F0,         DurationSeconds, SampleRateHz, Seed + 1)).Should().NotBe(baseline);
    }

    // -------------------- G-PHD5_2-5 : preset bank actually matters
    [Fact]
    public void G_PHD5_2_5_tabla_and_mridangam_differ_at_identical_inputs()
    {
        if (!Active) return;
        var t = BandedWaveguideBarKernel.Synth("tabla",     F0, DurationSeconds, SampleRateHz, Seed);
        var m = BandedWaveguideBarKernel.Synth("mridangam", F0, DurationSeconds, SampleRateHz, Seed);
        t.Length.Should().Be(m.Length);
        var ht = Convert.ToHexString(Blake2bHash.Hash(t, 32).Digest);
        var hm = Convert.ToHexString(Blake2bHash.Hash(m, 32).Digest);
        ht.Should().NotBe(hm, $"{Ns}|preset-bank-not-effective");
    }

    // -------------------- G-PHD5_2-6 : bytes ↔ receipt binding -----
    [Fact]
    public void G_PHD5_2_6_bundle_pcm_hash_matches_bytes_and_VerifyBytes_returns_true()
    {
        if (!Active) return;
        var (r, pcm) = BandedWaveguideBarKernel.Bundle(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        r.Schema.Should().Be(BandedBarSample.SchemaTag);
        r.InstrumentTag.Should().Be(Instrument);
        r.ModeCount.Should().Be(5);
        r.SampleCount.Should().Be(pcm.Length / 2);
        r.PcmByteLength.Should().Be(pcm.LongLength);
        r.PcmBytesHashBlake2b.Should().Be(Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest));
        BandedWaveguideBarKernel.VerifyBytes(r, pcm).Should().BeTrue();

        // Length mismatch
        BandedWaveguideBarKernel.VerifyBytes(r, pcm.Take(pcm.Length - 2).ToArray()).Should().BeFalse();
        // Content mismatch (same length)
        var tampered = (byte[])pcm.Clone();
        tampered[0] ^= 0xFF;
        BandedWaveguideBarKernel.VerifyBytes(r, tampered).Should().BeFalse();
    }

    // -------------------- G-PHD5_2-7 : sign + verify roundtrip -----
    [Fact]
    public void G_PHD5_2_7_signed_receipt_verifies_under_charter_triple()
    {
        if (!Active) return;
        var (r, _) = BandedWaveguideBarKernel.Bundle(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        var signed = BandedWaveguideBarKernel.Sign(r, D, E, N);
        signed.ReceiptHashBlake2b.Should().NotBeEmpty();
        signed.SignatureHex.Should().NotBeEmpty();
        BandedWaveguideBarKernel.Verify(signed, E, N).Should().BeTrue();
        // Unsigned bundle must NOT verify.
        BandedWaveguideBarKernel.Verify(r, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_2-8 : tamper refusal --------------
    [Fact]
    public void G_PHD5_2_8_tamper_on_any_signed_axis_breaks_verify()
    {
        if (!Active) return;
        var (r0, _) = BandedWaveguideBarKernel.Bundle(Instrument, F0, DurationSeconds, SampleRateHz, Seed);
        var s = BandedWaveguideBarKernel.Sign(r0, D, E, N);

        BandedWaveguideBarKernel.Verify(s with { InstrumentTag = "mridangam" },               E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { FundamentalHz = F0 + 0.5 },                  E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { DurationSeconds = DurationSeconds + 0.01 },  E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { SampleRateHz = 44100 },                      E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { Seed = Seed + 1 },                           E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { ModeCount = s.ModeCount + 1 },               E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { SampleCount = s.SampleCount + 1 },           E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { PcmByteLength = s.PcmByteLength + 2 },       E, N).Should().BeFalse();
        BandedWaveguideBarKernel.Verify(s with { PcmBytesHashBlake2b = "DEADBEEF" },          E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_2-9 : malformed args refused ------
    [Fact]
    public void G_PHD5_2_9_malformed_args_refused_with_namespaced_reason()
    {
        if (!Active) return;
        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth("", F0, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*instrument-tag-empty*");

        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth("kanjira", F0, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*unknown-instrument*kanjira*");

        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth(Instrument, double.NaN, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*fundamental-out-of-range*");

        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth(Instrument, 5.0, DurationSeconds, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*fundamental-out-of-range*");

        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth(Instrument, F0, 0.001, SampleRateHz, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*duration-out-of-range*");

        FluentActions.Invoking(() =>
                BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, 4000, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.banded.bar*sample-rate-out-of-range*");
    }

    // -------------------- G-PHD5_2-10 : non-trivial output ---------
    [Fact]
    public void G_PHD5_2_10_synth_actually_strikes_not_all_zero()
    {
        if (!Active) return;
        var pcm = BandedWaveguideBarKernel.Synth(Instrument, F0, DurationSeconds, SampleRateHz, Seed);

        // Read first 128 samples; require non-zero energy.
        int nonZero = 0;
        long energy = 0;
        int n = Math.Min(128, pcm.Length / 2);
        for (int i = 0; i < n; i++)
        {
            short s = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2, 2));
            if (s != 0) nonZero++;
            energy += Math.Abs((int)s);
        }
        nonZero.Should().BeGreaterThan(64, $"{Ns}|strike-too-quiet|nonZero={nonZero}");
        energy.Should().BeGreaterThan(1000, $"{Ns}|strike-energy-too-low|energy={energy}");
    }
}
