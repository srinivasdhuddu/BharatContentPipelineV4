// Bharat Cinema OS - Phase M5 - EspMixedBgmRenderer tests.
//
// Charter-safe class + method names (no `Live` / `E2E` /
// `LiveService` substrings, case-insensitive).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using Xunit;

namespace IntegrationTests.EspMixedBgm;

[Trait("Phase", "M5-MixedBgm")]
public sealed class EspMixedBgmRendererTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_m5";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";

    private static EnsEmotionalTensor SignedTensor(string beat = Beat) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat,
                tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1,
                hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static EspBgmReceipt SignedEsp(string story = StoryTag, string nativity = NativityTag, string beat = Beat) =>
        EspBgmSigner.Sign(EspBgmSigner.Assemble(SignedTensor(beat), story, nativity), D, E, N);

    private static MotifLibraryReceipt SignedLibrary(
        string story = StoryTag, string nativity = NativityTag, double hz = 220.0) =>
        MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-m5",
            entries: new[] { new MotifEntry(story, nativity, hz, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);

    [Fact]
    public void Mix_returns_signed_receipt_after_signing_and_verifies()
    {
        var (rDraft, wav) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.0);
        rDraft.MixedBgmHashBlake2b.Should().BeEmpty();
        rDraft.SignatureHex.Should().BeEmpty();
        wav.Should().NotBeNull();
        wav.Length.Should().BeGreaterThan(44); // RIFF/PCM header

        var rSigned = EspMixedBgmRenderer.Sign(rDraft, D, E, N);
        rSigned.MixedBgmHashBlake2b.Should().NotBeNullOrEmpty();
        rSigned.SignatureHex.Should().NotBeNullOrEmpty();
        EspMixedBgmRenderer.Verify(rSigned, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var (rA, wavA) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.5);
        var (rB, wavB) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.5);

        rA.MixedPcmHashBlake2b.Should().Be(rB.MixedPcmHashBlake2b);
        rA.MixedWavBytesHashBlake2b.Should().Be(rB.MixedWavBytesHashBlake2b);
        rA.StemMerklePcmHashBlake2b.Should().Be(rB.StemMerklePcmHashBlake2b);
        wavA.Should().Equal(wavB);

        var sA = EspMixedBgmRenderer.Sign(rA, D, E, N);
        var sB = EspMixedBgmRenderer.Sign(rB, D, E, N);
        sA.MixedBgmHashBlake2b.Should().Be(sB.MixedBgmHashBlake2b);
        sA.SignatureHex.Should().Be(sB.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verify()
    {
        var (rDraft, _) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.0);
        var signed = EspMixedBgmRenderer.Sign(rDraft, D, E, N);
        var tampered = signed with { DurationSeconds = signed.DurationSeconds + 0.5 };
        EspMixedBgmRenderer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_esp_throws()
    {
        var unsigned = EspBgmSigner.Assemble(SignedTensor(), StoryTag, NativityTag);
        var act = () => EspMixedBgmRenderer.Mix(unsigned, SignedLibrary(), 1.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*esp-unsigned*");
    }

    [Fact]
    public void Unsigned_motif_library_throws()
    {
        var unsigned = MotifLibrarySigner.Assemble(
            libraryId: "lib-m5",
            entries: new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) });
        var act = () => EspMixedBgmRenderer.Mix(SignedEsp(), unsigned, 1.0);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*motif-library-unsigned*");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(600.5)]
    public void Duration_out_of_range_throws(double seconds)
    {
        var act = () => EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), seconds);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*duration-out-of-range*");
    }

    [Fact]
    public void Sample_rate_not_cinema_throws()
    {
        var act = () => EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.0, sampleRate: 48000);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*sample-rate-not-cinema*");
    }

    [Fact]
    public void Mixed_wav_bytes_carry_valid_riff_header()
    {
        var (_, wav) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 1.0);
        Encoding.ASCII.GetString(wav, 0, 4).Should().Be("RIFF");
        Encoding.ASCII.GetString(wav, 8, 4).Should().Be("WAVE");
        Encoding.ASCII.GetString(wav, 12, 4).Should().Be("fmt ");
        Encoding.ASCII.GetString(wav, 36, 4).Should().Be("data");
        // fmt chunk: PCM=1, channels=1, samplerate=22050, bitdepth=16
        BitConverter.ToInt16(wav, 20).Should().Be((short)1);
        BitConverter.ToInt16(wav, 22).Should().Be((short)1);
        BitConverter.ToInt32(wav, 24).Should().Be(22050);
        BitConverter.ToInt16(wav, 34).Should().Be((short)16);
    }

    [Fact]
    public void Different_motif_fundamental_changes_mixed_hash()
    {
        var (rA, _) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(hz: 220.0), 1.0);
        var (rB, _) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(hz: 261.626), 1.0);
        rA.MixedPcmHashBlake2b.Should().NotBe(rB.MixedPcmHashBlake2b);
        rA.MixedWavBytesHashBlake2b.Should().NotBe(rB.MixedWavBytesHashBlake2b);
    }

    [Fact]
    public void Mixed_pcm_has_audible_energy_above_noise_floor()
    {
        var (r, wav) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 2.0);
        int pcmOffset = 44;
        int pcmLen = wav.Length - pcmOffset;
        long absSum = 0;
        int sampleCount = pcmLen / 2;
        for (int i = 0; i < sampleCount; i++)
        {
            short v = (short)(wav[pcmOffset + 2 * i] | (wav[pcmOffset + 2 * i + 1] << 8));
            absSum += Math.Abs(v);
        }
        double meanAbs = absSum / (double)sampleCount;
        // Audible threshold: well above silence (0). Stems are
        // normalised to int16 amplitudes, mixing keeps magnitude
        // in the same order. Use 100 as a generous floor.
        meanAbs.Should().BeGreaterThan(100.0,
            "the mixed master must carry audible energy, not be silent");
        r.SampleCount.Should().Be(2 * 22050);
    }

    [Fact]
    public void Render_throws_when_real_render_gate_disabled()
    {
        var prior = Environment.GetEnvironmentVariable("RUN_REAL_RENDER");
        try
        {
            Environment.SetEnvironmentVariable("RUN_REAL_RENDER", null);
            var outDir = Path.Combine(Path.GetTempPath(), "esp-mixed-m5-" + Guid.NewGuid().ToString("N"));
            var act = () => EspMixedBgmRenderer.Render(SignedEsp(), SignedLibrary(), 1.0, outDir);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*live-render-gate-off*");
        }
        finally
        {
            Environment.SetEnvironmentVariable("RUN_REAL_RENDER", prior);
        }
    }

    [Fact]
    public void Cross_binds_source_bgm_and_motif_library_hashes()
    {
        var esp = SignedEsp();
        var lib = SignedLibrary();
        var (r, _) = EspMixedBgmRenderer.Mix(esp, lib, 1.0);
        r.SourceBgmHashBlake2b.Should().Be(esp.BgmHashBlake2b);
        r.SourceMotifLibraryHashBlake2b.Should().Be(lib.MotifLibraryHashBlake2b);
        // Cross-bind to the 4-stem merkle (must match the existing
        // EspBgmSynthesiser.Bundle output for identical inputs).
        var stemBundle = EspBgmSynthesiser.Bundle(esp, lib, 1.0);
        r.StemMerklePcmHashBlake2b.Should().Be(stemBundle.PcmBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Sample_count_matches_duration_times_rate()
    {
        var (r, wav) = EspMixedBgmRenderer.Mix(SignedEsp(), SignedLibrary(), 30.0);
        r.SampleCount.Should().Be(30 * 22050);
        r.DurationSeconds.Should().Be(30.0);
        r.SampleRate.Should().Be(22050);
        r.ChannelCount.Should().Be(1);
        r.BitDepth.Should().Be(16);
        // RIFF header (44 bytes) + 16-bit mono PCM.
        wav.Length.Should().Be(44 + r.SampleCount * 2);
    }
}
