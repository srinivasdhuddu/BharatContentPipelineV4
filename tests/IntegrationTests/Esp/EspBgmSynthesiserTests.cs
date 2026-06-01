// Bharat Cinema OS - Epic L2 - EspBgmSynthesiser tests.
//
// Test class name `EspBgmSynthesiserTests` avoids charter-filter
// substrings `Live`, `E2E`, `LiveService`.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using Xunit;

namespace IntegrationTests.Esp;

[Trait("Phase", "L2-EspAudioBytes")]
public sealed class EspBgmSynthesiserTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_l2";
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

    private static MotifLibraryReceipt SignedLibrary(string story = StoryTag, string nativity = NativityTag, double hz = 220.0) =>
        MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-l2",
            entries: new[] { new MotifEntry(story, nativity, hz, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);

    private static WavBundleReceipt SignedBundle(double seconds = 1.0) =>
        EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), seconds), D, E, N);

    [Fact]
    public void Bundle_happy_path_returns_signed_receipt_and_verifies()
    {
        var b = SignedBundle();
        b.Schema.Should().Be(WavBundleReceipt.SchemaTag);
        b.BeatId.Should().Be(Beat);
        b.StoryAxisTag.Should().Be(StoryTag);
        b.NativityAxisTag.Should().Be(NativityTag);
        b.BackendKind.Should().Be(WavBundleReceipt.BackendDeterministicSynth);
        b.SampleRate.Should().Be(WavBundleReceipt.DefaultSampleRate);
        b.ChannelCount.Should().Be(1);
        b.BitDepth.Should().Be(16);
        b.StemCount.Should().Be(WavBundleReceipt.FixedStemCount);
        b.SamplesPerStem.Should().Be(WavBundleReceipt.DefaultSampleRate); // 1s at 22050
        b.PcmBytesMerkleHashBlake2b.Should().NotBeEmpty();
        b.SourceBgmHashBlake2b.Should().NotBeEmpty();
        b.SourceMotifLibraryHashBlake2b.Should().NotBeEmpty();
        EspBgmSynthesiser.Verify(b, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = SignedBundle();
        var b = SignedBundle();
        a.WavBundleHashBlake2b.Should().Be(b.WavBundleHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.PcmBytesMerkleHashBlake2b.Should().Be(b.PcmBytesMerkleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var b = SignedBundle();
        var bad = b with { SamplesPerStem = b.SamplesPerStem + 1 };
        EspBgmSynthesiser.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_esp_throws()
    {
        var ens = SignedTensor();
        var unsignedEsp = EspBgmSigner.Assemble(ens, StoryTag, NativityTag); // not signed
        Action act = () => EspBgmSynthesiser.Bundle(unsignedEsp, SignedLibrary(), 1.0);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("esp-unsigned"));
    }

    [Fact]
    public void Unsigned_motif_library_throws()
    {
        var lib = MotifLibrarySigner.Assemble("lib-unsigned",
            new[] { new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200 }) });
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), lib, 1.0);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("motif-library-unsigned"));
    }

    [Fact]
    public void Missing_motif_for_axis_throws()
    {
        var lib = SignedLibrary(story: "T1-other", nativity: "N2-other");
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), lib, 1.0);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("motif-not-found"));
    }

    [Fact]
    public void Duration_below_min_throws()
    {
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), 0.0);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("duration-out-of-range"));
    }

    [Fact]
    public void Duration_above_max_throws()
    {
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), 10_000.0);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("duration-out-of-range"));
    }

    [Fact]
    public void Sample_rate_below_min_throws()
    {
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), 1.0, sampleRate: 100);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("sample-rate-out-of-range"));
    }

    [Fact]
    public void Unknown_backend_kind_throws()
    {
        Action act = () => EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), 1.0, backendKind: "ffmpeg-mystery");
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("backend-kind-unknown"));
    }

    [Fact]
    public void Different_duration_changes_merkle_and_signature()
    {
        var a = SignedBundle(1.0);
        var b = SignedBundle(2.0);
        a.PcmBytesMerkleHashBlake2b.Should().NotBe(b.PcmBytesMerkleHashBlake2b);
        a.WavBundleHashBlake2b.Should().NotBe(b.WavBundleHashBlake2b);
        a.SamplesPerStem.Should().Be(WavBundleReceipt.DefaultSampleRate);
        b.SamplesPerStem.Should().Be(WavBundleReceipt.DefaultSampleRate * 2);
    }

    [Fact]
    public void Different_motif_fundamental_changes_merkle()
    {
        var ra = EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(hz: 220.0), 1.0), D, E, N);
        var rb = EspBgmSynthesiser.Sign(EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(hz: 440.0), 1.0), D, E, N);
        ra.PcmBytesMerkleHashBlake2b.Should().NotBe(rb.PcmBytesMerkleHashBlake2b);
        ra.SourceMotifLibraryHashBlake2b.Should().NotBe(rb.SourceMotifLibraryHashBlake2b);
    }

    [Fact]
    public void Cross_binds_source_bgm_and_motif_library_hashes()
    {
        var esp = SignedEsp();
        var lib = SignedLibrary();
        var b = EspBgmSynthesiser.Bundle(esp, lib, 1.0);
        b.SourceBgmHashBlake2b.Should().Be(esp.BgmHashBlake2b);
        b.SourceMotifLibraryHashBlake2b.Should().Be(lib.MotifLibraryHashBlake2b);
    }

    [Fact]
    public void Render_throws_when_gate_off()
    {
        // Charter NEVER sets RUN_REAL_RENDER=1, so the live path
        // must throw rather than silently produce stub-backend bytes.
        Environment.GetEnvironmentVariable(EspBgmSynthesiser.GateEnvVar).Should().NotBe("1");
        var outDir = Path.Combine(Path.GetTempPath(), "l2-no-gate-" + Guid.NewGuid().ToString("N"));
        Action act = () => EspBgmSynthesiser.Render(SignedEsp(), SignedLibrary(), 1.0, outDir);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("live-synth-gate-off"));
    }

    [Fact]
    public void Motif_library_duplicate_axis_pair_throws_at_assemble()
    {
        Action act = () => MotifLibrarySigner.Assemble("dup",
            new[]
            {
                new MotifEntry(StoryTag, NativityTag, 220.0, new[] { 0, 200 }),
                new MotifEntry(StoryTag, NativityTag, 330.0, new[] { 0, 400 }),
            });
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("duplicate-axis-pair"));
    }

    [Fact]
    public void Motif_library_out_of_range_fundamental_throws()
    {
        Action act = () => MotifLibrarySigner.Assemble("bad-hz",
            new[] { new MotifEntry(StoryTag, NativityTag, 10.0, new[] { 0, 200 }) });
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("fundamental-hz-out-of-range"));
    }
}
