// Bharat Cinema OS - Phase D5.1 - Waveguide-string lock gate.
//
// Pins the deterministic CONTRACT of KarplusStrongStringKernel:
//
//   - Ns + schema verbatim;
//   - SR×duration sample-count math;
//   - byte-identical replay across calls;
//   - changing any axis of (instrument, f0, duration, SR, decay,
//     seed) changes the PCM hash;
//   - bytes ↔ receipt cryptographic binding;
//   - signed receipt Verify roundtrip;
//   - tamper refusal on every signed axis;
//   - malformed args refused with namespaced reason;
//   - VerifyBytes refuses on length mismatch + content mismatch;
//   - first few PCM samples NOT all zero (synth actually rings).
//
// Env flag = "RUN_PHASE_D_WAVEGUIDE_STRING_LOCK".
// Reason-trace Ns = "phase-d.waveguide-string.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Buffers.Binary;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

public sealed class PhaseDWaveguideStringLockGate
{
    public const string Ns      = "phase-d.waveguide-string.lock";
    public const string EnvFlag = "RUN_PHASE_D_WAVEGUIDE_STRING_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // Frozen witness fixtures from D5 architecture plan.
    private const string Instrument      = "sitar";
    private const double F0Sa            = 261.6256;        // C4 reference
    private const double DurationSeconds = 0.25;
    private const int    SampleRateHz    = 48000;
    private const double Decay           = 0.996;
    private const long   Seed            = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // -------------------- G-PHD5_1-1 : Ns + schema -----------------
    [Fact]
    public void G_PHD5_1_1_ns_and_schema_pinned_verbatim()
    {
        if (!Active) return;
        KarplusStrongStringKernel.Ns.Should().Be("rcos.bse.waveguide.string");
        WaveguideStringSample.SchemaTag.Should().Be("rcos.bse.waveguide.string.v1");
        KarplusStrongStringKernel.DefaultSampleRateHz.Should().Be(48000);
        KarplusStrongStringKernel.DefaultDecay.Should().Be(0.996);
    }

    // -------------------- G-PHD5_1-2 : sample-count math -----------
    [Fact]
    public void G_PHD5_1_2_sample_count_equals_round_SR_times_duration()
    {
        if (!Active) return;
        var pcm = KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        int expected = (int)Math.Round(SampleRateHz * DurationSeconds, MidpointRounding.AwayFromZero);
        (pcm.Length / 2).Should().Be(expected);
        pcm.Length.Should().Be(expected * 2);
    }

    // -------------------- G-PHD5_1-3 : byte-identical replay -------
    [Fact]
    public void G_PHD5_1_3_byte_identical_replay_for_same_inputs()
    {
        if (!Active) return;
        var a = KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        var b = KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        a.Should().Equal(b);
        var ha = Convert.ToHexString(Blake2bHash.Hash(a, 32).Digest);
        var hb = Convert.ToHexString(Blake2bHash.Hash(b, 32).Digest);
        ha.Should().Be(hb);
    }

    // -------------------- G-PHD5_1-4 : every axis changes hash -----
    [Fact]
    public void G_PHD5_1_4_changing_any_synth_axis_changes_pcm_hash()
    {
        if (!Active) return;
        string H(byte[] b) => Convert.ToHexString(Blake2bHash.Hash(b, 32).Digest);
        var baseline = H(KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed));

        H(KarplusStrongStringKernel.Synth("veena",     F0Sa,         DurationSeconds, SampleRateHz, Decay,    Seed)).Should().NotBe(baseline);
        H(KarplusStrongStringKernel.Synth(Instrument,  F0Sa + 1.0,   DurationSeconds, SampleRateHz, Decay,    Seed)).Should().NotBe(baseline);
        H(KarplusStrongStringKernel.Synth(Instrument,  F0Sa,         DurationSeconds + 0.01, SampleRateHz, Decay, Seed)).Should().NotBe(baseline);
        H(KarplusStrongStringKernel.Synth(Instrument,  F0Sa,         DurationSeconds, 44100,       Decay,    Seed)).Should().NotBe(baseline);
        H(KarplusStrongStringKernel.Synth(Instrument,  F0Sa,         DurationSeconds, SampleRateHz, Decay - 0.001, Seed)).Should().NotBe(baseline);
        H(KarplusStrongStringKernel.Synth(Instrument,  F0Sa,         DurationSeconds, SampleRateHz, Decay,    Seed + 1)).Should().NotBe(baseline);
    }

    // -------------------- G-PHD5_1-5 : bytes ↔ receipt binding -----
    [Fact]
    public void G_PHD5_1_5_bundle_pcm_hash_matches_actual_bytes_and_VerifyBytes_returns_true()
    {
        if (!Active) return;
        var (r, pcm) = KarplusStrongStringKernel.Bundle(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        r.Schema.Should().Be(WaveguideStringSample.SchemaTag);
        r.InstrumentTag.Should().Be(Instrument);
        r.SampleCount.Should().Be(pcm.Length / 2);
        r.PcmByteLength.Should().Be(pcm.LongLength);
        r.PcmBytesHashBlake2b.Should().Be(Convert.ToHexString(Blake2bHash.Hash(pcm, 32).Digest));
        KarplusStrongStringKernel.VerifyBytes(r, pcm).Should().BeTrue();
    }

    // -------------------- G-PHD5_1-6 : VerifyBytes refusals --------
    [Fact]
    public void G_PHD5_1_6_VerifyBytes_refuses_on_length_or_content_mismatch()
    {
        if (!Active) return;
        var (r, pcm) = KarplusStrongStringKernel.Bundle(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        // Length mismatch
        KarplusStrongStringKernel.VerifyBytes(r, pcm.Take(pcm.Length - 2).ToArray()).Should().BeFalse();
        // Content mismatch (same length)
        var tampered = (byte[])pcm.Clone();
        tampered[0] ^= 0xFF;
        KarplusStrongStringKernel.VerifyBytes(r, tampered).Should().BeFalse();
    }

    // -------------------- G-PHD5_1-7 : sign + verify roundtrip -----
    [Fact]
    public void G_PHD5_1_7_signed_receipt_verifies_under_charter_triple()
    {
        if (!Active) return;
        var (r, _) = KarplusStrongStringKernel.Bundle(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        var signed = KarplusStrongStringKernel.Sign(r, D, E, N);
        signed.ReceiptHashBlake2b.Should().NotBeEmpty();
        signed.SignatureHex.Should().NotBeEmpty();
        KarplusStrongStringKernel.Verify(signed, E, N).Should().BeTrue();
        // Unsigned bundle must NOT verify.
        KarplusStrongStringKernel.Verify(r, E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_1-8 : tamper refusal --------------
    [Fact]
    public void G_PHD5_1_8_tamper_on_any_signed_axis_breaks_verify()
    {
        if (!Active) return;
        var (r0, _) = KarplusStrongStringKernel.Bundle(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);
        var s = KarplusStrongStringKernel.Sign(r0, D, E, N);

        KarplusStrongStringKernel.Verify(s with { InstrumentTag = "veena" },                  E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { FundamentalHz = F0Sa + 0.5 },               E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { DurationSeconds = DurationSeconds + 0.01 }, E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { SampleRateHz = 44100 },                     E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { DecayPerSample = Decay - 0.001 },           E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { Seed = Seed + 1 },                          E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { SampleCount = s.SampleCount + 1 },          E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { PcmByteLength = s.PcmByteLength + 2 },      E, N).Should().BeFalse();
        KarplusStrongStringKernel.Verify(s with { PcmBytesHashBlake2b = "DEADBEEF" },         E, N).Should().BeFalse();
    }

    // -------------------- G-PHD5_1-9 : malformed args refused ------
    [Fact]
    public void G_PHD5_1_9_malformed_args_refused_with_namespaced_reason()
    {
        if (!Active) return;
        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth("", F0Sa, DurationSeconds, SampleRateHz, Decay, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*instrument-tag-empty*");

        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth(Instrument, double.NaN, DurationSeconds, SampleRateHz, Decay, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*fundamental-out-of-range*");

        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth(Instrument, 5.0, DurationSeconds, SampleRateHz, Decay, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*fundamental-out-of-range*");

        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth(Instrument, F0Sa, 0.001, SampleRateHz, Decay, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*duration-out-of-range*");

        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, 4000, Decay, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*sample-rate-out-of-range*");

        FluentActions.Invoking(() =>
                KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, 0.5, Seed))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.bse.waveguide.string*decay-out-of-range*");
    }

    // -------------------- G-PHD5_1-10 : non-trivial output ---------
    [Fact]
    public void G_PHD5_1_10_synth_actually_rings_not_all_zero()
    {
        if (!Active) return;
        var pcm = KarplusStrongStringKernel.Synth(Instrument, F0Sa, DurationSeconds, SampleRateHz, Decay, Seed);

        // Read first 64 samples; require non-zero energy.
        int nonZero = 0;
        long energy = 0;
        for (int i = 0; i < 64 && i * 2 + 1 < pcm.Length; i++)
        {
            short s = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2, 2));
            if (s != 0) nonZero++;
            energy += Math.Abs((int)s);
        }
        nonZero.Should().BeGreaterThan(32, $"{Ns}|burst-too-quiet|nonZero={nonZero}");
        energy.Should().BeGreaterThan(1000, $"{Ns}|burst-energy-too-low|energy={energy}");
    }
}
