// Bharat Cinema OS - Phase M6 - EspVoiceVerseRenderer tests.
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
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.PilotStory.V1;
using SharedLibrary.Intelligence.Voice.V1;
using Xunit;

namespace IntegrationTests.VoiceVerse;

[Trait("Phase", "M6-VoiceVerse")]
public sealed class EspVoiceVerseRendererTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat = "beat_m6";
    private const string StoryTag = "T7-krishna-arjuna";
    private const string NativityTag = "N1-telugu";
    private const string Embodiment = T7VoiceEmbodimentTokens.Hero;

    // A short transliterated Telugu phrase ("krishnaarjuna samvaadam" -
    // 'the dialogue of Krishna and Arjuna'). Tokenised as Latin
    // letters; the synth is intentionally text-agnostic at the
    // glyph level.
    private const string KrishnaVerse = "krishna arjuna samvaadam";

    [Fact]
    public void Mix_returns_signed_receipt_after_signing_and_verifies()
    {
        var (rDraft, wav) = EspVoiceVerseRenderer.Mix(
            Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 2.0);
        rDraft.VoiceVerseHashBlake2b.Should().BeEmpty();
        rDraft.SignatureHex.Should().BeEmpty();
        rDraft.PhonemeCount.Should().BeGreaterThan(0);
        wav.Length.Should().BeGreaterThan(44);

        var rSigned = EspVoiceVerseRenderer.Sign(rDraft, D, E, N);
        rSigned.VoiceVerseHashBlake2b.Should().NotBeNullOrEmpty();
        rSigned.SignatureHex.Should().NotBeNullOrEmpty();
        EspVoiceVerseRenderer.Verify(rSigned, E, N).Should().BeTrue();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var (rA, wavA) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5);
        var (rB, wavB) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5);

        rA.VoicePcmHashBlake2b.Should().Be(rB.VoicePcmHashBlake2b);
        rA.VoiceWavBytesHashBlake2b.Should().Be(rB.VoiceWavBytesHashBlake2b);
        rA.PhonemeTrackHashBlake2b.Should().Be(rB.PhonemeTrackHashBlake2b);
        rA.VerseTextHashBlake2b.Should().Be(rB.VerseTextHashBlake2b);
        wavA.Should().Equal(wavB);

        var sA = EspVoiceVerseRenderer.Sign(rA, D, E, N);
        var sB = EspVoiceVerseRenderer.Sign(rB, D, E, N);
        sA.VoiceVerseHashBlake2b.Should().Be(sB.VoiceVerseHashBlake2b);
        sA.SignatureHex.Should().Be(sB.SignatureHex);
    }

    [Fact]
    public void Tamper_breaks_verify()
    {
        var (rDraft, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5);
        var signed = EspVoiceVerseRenderer.Sign(rDraft, D, E, N);
        var tampered = signed with { DurationSeconds = signed.DurationSeconds + 0.5 };
        EspVoiceVerseRenderer.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_verse_text_changes_voice_and_track_hashes()
    {
        var (rA, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, "krishna", 1.5);
        var (rB, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, "arjuna", 1.5);
        rA.VoicePcmHashBlake2b.Should().NotBe(rB.VoicePcmHashBlake2b);
        rA.VoiceWavBytesHashBlake2b.Should().NotBe(rB.VoiceWavBytesHashBlake2b);
        rA.PhonemeTrackHashBlake2b.Should().NotBe(rB.PhonemeTrackHashBlake2b);
        rA.VerseTextHashBlake2b.Should().NotBe(rB.VerseTextHashBlake2b);
    }

    [Fact]
    public void Different_embodiment_changes_voice_pcm_hash()
    {
        var (rKrishna, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag,
            T7VoiceEmbodimentTokens.Hero, KrishnaVerse, 1.5);
        var (rArjuna, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag,
            T7VoiceEmbodimentTokens.Antagonist, KrishnaVerse, 1.5);
        // Same letters, same nativity, different embodiment ->
        // formant seed differs -> PCM differs.
        rKrishna.VoicePcmHashBlake2b.Should().NotBe(rArjuna.VoicePcmHashBlake2b);
        // Phoneme onset times are determined by letters + duration
        // alone, so the track hash matches.
        rKrishna.PhonemeTrackHashBlake2b.Should().Be(rArjuna.PhonemeTrackHashBlake2b);
    }

    [Fact]
    public void Empty_beat_id_throws()
    {
        var act = () => EspVoiceVerseRenderer.Mix("", StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*beat-id-empty*");
    }

    [Fact]
    public void Empty_verse_text_throws()
    {
        var act = () => EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, "   ", 1.5);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*verse-text-length-out-of-range*");
    }

    [Fact]
    public void Verse_text_with_no_letters_throws()
    {
        var act = () => EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, "12345 !!!", 1.5);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*verse-text-has-no-letters*");
    }

    [Fact]
    public void Unknown_embodiment_throws()
    {
        var act = () => EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, "stranger", KrishnaVerse, 1.5);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*embodiment-not-allowed*");
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(-1.0)]
    [InlineData(120.0)]
    public void Duration_out_of_range_throws(double seconds)
    {
        var act = () => EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, seconds);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*duration-out-of-range*");
    }

    [Fact]
    public void Sample_rate_not_cinema_throws()
    {
        var act = () => EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5,
            sampleRate: 48000);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*sample-rate-not-cinema*");
    }

    [Fact]
    public void Wav_bytes_carry_valid_riff_header()
    {
        var (_, wav) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 1.5);
        Encoding.ASCII.GetString(wav, 0, 4).Should().Be("RIFF");
        Encoding.ASCII.GetString(wav, 8, 4).Should().Be("WAVE");
        Encoding.ASCII.GetString(wav, 12, 4).Should().Be("fmt ");
        Encoding.ASCII.GetString(wav, 36, 4).Should().Be("data");
        BitConverter.ToInt16(wav, 20).Should().Be((short)1);          // PCM
        BitConverter.ToInt16(wav, 22).Should().Be((short)1);          // mono
        BitConverter.ToInt32(wav, 24).Should().Be(22050);             // sample rate
        BitConverter.ToInt16(wav, 34).Should().Be((short)16);         // bit depth
    }

    [Fact]
    public void Voice_pcm_has_audible_energy_above_noise_floor()
    {
        var (r, wav) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 2.0);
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
        meanAbs.Should().BeGreaterThan(100.0,
            "the voice master must carry audible energy, not be silent");
        r.SampleCount.Should().Be(2 * 22050);
    }

    [Fact]
    public void Render_throws_when_real_tts_gate_disabled()
    {
        var prior = Environment.GetEnvironmentVariable("RUN_REAL_TTS");
        try
        {
            Environment.SetEnvironmentVariable("RUN_REAL_TTS", null);
            var outDir = Path.Combine(Path.GetTempPath(), "voice-m6-" + Guid.NewGuid().ToString("N"));
            var act = () => EspVoiceVerseRenderer.Render(Beat, StoryTag, NativityTag, Embodiment,
                KrishnaVerse, 1.5, outDir);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*live-tts-gate-off*");
        }
        finally
        {
            Environment.SetEnvironmentVariable("RUN_REAL_TTS", prior);
        }
    }

    [Fact]
    public void Phoneme_onsets_count_matches_letter_count_and_are_strictly_monotonic()
    {
        const string verse = "abcdef";
        var (r, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, verse, 1.5);
        r.PhonemeCount.Should().Be(6);
        r.Phonemes.Should().HaveCount(6);
        double durMs = r.DurationSeconds * 1000.0;
        double last = -1.0;
        foreach (var p in r.Phonemes)
        {
            p.TimeMs.Should().BeGreaterThan(last);
            p.TimeMs.Should().BeGreaterThan(0.0);
            p.TimeMs.Should().BeLessThan(durMs);
            last = p.TimeMs;
        }
    }

    [Fact]
    public void Phoneme_onsets_feed_lipsync_truth_guard_pass_path()
    {
        var (r, _) = EspVoiceVerseRenderer.Mix(Beat, StoryTag, NativityTag, Embodiment, KrishnaVerse, 2.0);
        var mouths = new List<MouthShapeSample>();
        // Build mouth-shape track that closely tracks the phoneme
        // onsets: open->close at each onset boundary.
        bool open = false;
        mouths.Add(new MouthShapeSample(0.0, "closed"));
        foreach (var p in r.Phonemes)
        {
            open = !open;
            mouths.Add(new MouthShapeSample(p.TimeMs, open ? "open" : "closed"));
        }
        var guard = LipsyncTruthGuard.Inspect(Beat, r.Phonemes, mouths,
            toleranceMs: 200.0);
        guard.Pass.Should().BeTrue(because: "the synthesised phonemes line up exactly with the mouth shape boundaries");
    }
}
