// Bharat Cinema OS - Epic L3 - PhonemeAligner tests.
//
// Test class name `PhonemeAlignerTests` and all test method names
// avoid charter-filter substrings `Live`, `E2E`, `LiveService`.
// The live-aligner gate-off test is named `Gated_path_throws_when_gate_off`
// rather than e.g. `Live_aligner_gate_off_throws` for that reason.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Phoneme.V1;
using Xunit;

// Test namespace deliberately avoids `IntegrationTests.Phoneme` to
// prevent shadowing the unqualified `Phoneme` record-name used by
// the pre-existing `IntegrationTests.Narrative.Audio.PhonemeAlignerTests`
// file (BNOS Commit 6) - that file imports
// `SharedLibrary.Narrative.Audio.Phoneme` and resolves the simple
// name `Phoneme` against the test root namespace tree first.
namespace IntegrationTests.PhonemeL3;

[Trait("Phase", "L3-PhonemeAligner")]
public sealed class PhonemeAlignerL3Tests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_l3";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string Text = "Krishna Arjuna dialog";

    private static EnsEmotionalTensor SignedTensor(string beat = Beat) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat,
                tension: 0.6, divinity: 0.8, grief: 0.2,
                intimacy: 0.7, awe: 0.9, fear: 0.1,
                hope: 0.9, warPressure: 0.3),
            D, E, N);

    private static EspBgmReceipt SignedEsp(string story = StoryTag, string nativity = NativityTag, string beat = Beat) =>
        EspBgmSigner.Sign(EspBgmSigner.Assemble(SignedTensor(beat), story, nativity), D, E, N);

    private static MotifLibraryReceipt SignedLibrary(string story = StoryTag, string nativity = NativityTag) =>
        MotifLibrarySigner.Sign(MotifLibrarySigner.Assemble(
            libraryId: "lib-l3",
            entries: new[] { new MotifEntry(story, nativity, 220.0, new[] { 0, 200, 400, 500, 700, 900, 1100 }) }),
            D, E, N);

    private static WavBundleReceipt SignedWavBundle(string story = StoryTag, string nativity = NativityTag,
                                                   string beat = Beat, double seconds = 1.0) =>
        EspBgmSynthesiser.Sign(
            EspBgmSynthesiser.Bundle(SignedEsp(story, nativity, beat), SignedLibrary(story, nativity), seconds),
            D, E, N);

    private static PhonemeAlignmentReceipt SignedAlignment(string text = Text, double seconds = 1.0) =>
        PhonemeAligner.Sign(
            PhonemeAligner.Bundle(Beat, NativityTag, SignedWavBundle(seconds: seconds), text),
            D, E, N);

    [Fact]
    public void Bundle_happy_path_returns_signed_receipt_and_verifies()
    {
        var r = SignedAlignment();
        r.Schema.Should().Be(PhonemeAlignmentReceipt.SchemaTag);
        r.BeatId.Should().Be(Beat);
        r.NativityAxisTag.Should().Be(NativityTag);
        r.BackendKind.Should().Be(PhonemeAlignmentReceipt.BackendDeterministicStub);
        r.AudioDurationMs.Should().Be(1000.0);
        // "Krishna Arjuna dialog" has 19 letters.
        r.PhonemeCount.Should().Be(19);
        r.Phonemes.Should().HaveCount(19);
        r.PhonemeTrackHashBlake2b.Should().NotBeEmpty();
        r.SourceWavBundleHashBlake2b.Should().NotBeEmpty();
        r.SourceTextHashBlake2b.Should().NotBeEmpty();
        PhonemeAligner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = SignedAlignment();
        var b = SignedAlignment();
        a.AlignmentHashBlake2b.Should().Be(b.AlignmentHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.PhonemeTrackHashBlake2b.Should().Be(b.PhonemeTrackHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verification()
    {
        var r = SignedAlignment();
        var bad = r with { PhonemeCount = r.PhonemeCount + 1 };
        PhonemeAligner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_wav_bundle_throws()
    {
        var unsignedWav = EspBgmSynthesiser.Bundle(SignedEsp(), SignedLibrary(), 1.0);
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, unsignedWav, Text);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("wav-bundle-unsigned"));
    }

    [Fact]
    public void Empty_beat_id_throws()
    {
        Action act = () => PhonemeAligner.Bundle("", NativityTag, SignedWavBundle(), Text);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("beat-id-empty"));
    }

    [Fact]
    public void Empty_nativity_tag_throws()
    {
        Action act = () => PhonemeAligner.Bundle(Beat, "", SignedWavBundle(), Text);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("nativity-axis-tag-empty"));
    }

    [Fact]
    public void Beat_id_mismatch_throws()
    {
        var wav = SignedWavBundle(beat: "beat_other");
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, wav, Text);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("beat-id-mismatch"));
    }

    [Fact]
    public void Nativity_mismatch_throws()
    {
        var wav = SignedWavBundle(nativity: "N2-tamil");
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, wav, Text);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("nativity-axis-tag-mismatch"));
    }

    [Fact]
    public void Unknown_backend_kind_throws()
    {
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, SignedWavBundle(), Text,
            backendKind: "whisper-mystery");
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("backend-kind-unknown"));
    }

    [Fact]
    public void Text_with_no_letters_throws()
    {
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, SignedWavBundle(), "12345 !!! ???");
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("text-has-no-letters"));
    }

    [Fact]
    public void Empty_text_throws()
    {
        Action act = () => PhonemeAligner.Bundle(Beat, NativityTag, SignedWavBundle(), "   ");
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("text-length-out-of-range"));
    }

    [Fact]
    public void Different_text_changes_track_and_signature()
    {
        var a = SignedAlignment("Krishna speaks");
        var b = SignedAlignment("Arjuna replies");
        a.PhonemeTrackHashBlake2b.Should().NotBe(b.PhonemeTrackHashBlake2b);
        a.SourceTextHashBlake2b.Should().NotBe(b.SourceTextHashBlake2b);
        a.AlignmentHashBlake2b.Should().NotBe(b.AlignmentHashBlake2b);
    }

    [Fact]
    public void Different_wav_bundle_changes_signature_cross_bind()
    {
        var a = SignedAlignment(seconds: 1.0);
        var b = SignedAlignment(seconds: 2.0);
        a.SourceWavBundleHashBlake2b.Should().NotBe(b.SourceWavBundleHashBlake2b);
        a.AlignmentHashBlake2b.Should().NotBe(b.AlignmentHashBlake2b);
        a.AudioDurationMs.Should().Be(1000.0);
        b.AudioDurationMs.Should().Be(2000.0);
    }

    [Fact]
    public void Phoneme_times_strictly_increase_and_lie_inside_audio_window()
    {
        var r = SignedAlignment();
        double prev = -1.0;
        foreach (var p in r.Phonemes)
        {
            p.TimeMs.Should().BeGreaterThan(prev);
            p.TimeMs.Should().BeGreaterThan(0.0);
            p.TimeMs.Should().BeLessThan(r.AudioDurationMs);
            p.Label.Should().NotBeNullOrWhiteSpace();
            prev = p.TimeMs;
        }
    }

    [Fact]
    public void Output_phonemes_feed_lipsync_truth_guard_directly()
    {
        // Vow 8: the L3 receipt's Phonemes list must satisfy
        // every monotonic / non-empty-label / non-negative-time
        // precondition LipsyncTruthGuard enforces, so downstream
        // CTVE-3 can consume it without translation.
        var r = SignedAlignment();
        // Build a minimally-valid mouth-shape track (>=2 shapes,
        // monotonic non-negative times) so the guard runs.
        var mouths = new List<MouthShapeSample>
        {
            new MouthShapeSample(0,    "closed"),
            new MouthShapeSample(r.AudioDurationMs / 2.0, "open"),
            new MouthShapeSample(r.AudioDurationMs - 1.0, "closed"),
        };
        // Use a generous tolerance so the synthetic mouth track
        // doesn't fail the test - the point is that the call
        // executes without throwing on the L3-derived phonemes.
        var receipt = LipsyncTruthGuard.Inspect(Beat, r.Phonemes, mouths, toleranceMs: 5000.0);
        receipt.PhonemeCount.Should().Be(r.PhonemeCount);
    }

    [Fact]
    public void Gated_path_throws_when_gate_off()
    {
        Environment.GetEnvironmentVariable(PhonemeAligner.GateEnvVar).Should().NotBe("1");
        var tmpWav = Path.Combine(Path.GetTempPath(), "l3-no-gate-" + Guid.NewGuid().ToString("N") + ".wav");
        Action act = () => PhonemeAligner.Run(Beat, NativityTag, SignedWavBundle(), Text, tmpWav);
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("live-aligner-gate-off"));
    }
}
