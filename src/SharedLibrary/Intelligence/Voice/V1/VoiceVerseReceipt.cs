// Bharat Cinema OS - Phase M6 - VoiceVerseReceipt.
//
// Sealed signed receipt for ONE Telugu verse rendered as a
// 22050 Hz mono signed 16-bit LE PCM WAV by the
// deterministic formant-stub voice synthesiser (or, when
// RUN_REAL_TTS=1 is set, the IndicTTS sidecar - DEFERRED, see
// substitution debt D-VOICE). The first-cinema (T7) verse use-case
// for this universal receipt is documented in
// `src/SharedLibrary/Intelligence/PilotStory/V1/Stories/<story-id>/`.
//
// Cross-binds:
//   - VerseTextHashBlake2b        = Blake2b-256 of UTF-8 of
//                                   trimmed verse text (caller-
//                                   supplied; auditable by any
//                                   consumer).
//   - PhonemeTrackHashBlake2b     = Blake2b-256 of the canonical
//                                   "LABEL@TIME|..." phoneme-onset
//                                   string. Same shape downstream
//                                   `CTVE-3 LipsyncTruthGuard`
//                                   consumes.
//   - VoicePcmHashBlake2b         = Blake2b-256 of the raw mixed
//                                   int16 LE PCM payload.
//   - VoiceWavBytesHashBlake2b    = Blake2b-256 of the complete
//                                   RIFF/PCM .wav byte payload.
//   - VoiceVerseHashBlake2b       = canonical-JSON Blake2b-256
//                                   bundle hash signed below.
//
// Schema tag: cinema.voice.verse.v1.

using System.Collections.Generic;
using SharedLibrary.Intelligence.Ctve.V1;

namespace SharedLibrary.Intelligence.Voice.V1;

public sealed record VoiceVerseReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    string EmbodimentId,
    string BackendKind,
    double DurationSeconds,
    int SampleRate,
    int ChannelCount,
    int BitDepth,
    int SampleCount,
    string VerseText,
    string VerseTextHashBlake2b,
    int PhonemeCount,
    IReadOnlyList<PhonemeOnset> Phonemes,
    string PhonemeTrackHashBlake2b,
    string VoicePcmHashBlake2b,
    string VoiceWavBytesHashBlake2b,
    string VoiceVerseHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.voice.verse.v1";

    /// <summary>
    /// Deterministic in-process formant stub used by the charter
    /// suite. Three sines per phoneme (F0 + F1 + F2) with a Hann
    /// window envelope. NOT a learned TTS model; opens D-VOICE.
    /// </summary>
    public const string BackendDeterministicFormantStub = "deterministic-formant-stub";

    /// <summary>
    /// Real IndicTTS sidecar invocation gated on RUN_REAL_TTS=1.
    /// Not implemented in M6 - the live path throws "live-tts-
    /// gate-off" today and the contract opens D-VOICE until the
    /// sidecar is wired.
    /// </summary>
    public const string BackendIndicTtsLive = "indic-tts-live";

    public const int CinemaSampleRate = 22050;
    public const int RequiredChannelCount = 1;
    public const int RequiredBitDepth = 16;

    public const double MinSeconds = 0.5;
    public const double MaxSeconds = 60.0;

    public const int MinVerseTextLength = 1;
    public const int MaxVerseTextLength = 10_000;

    public const string EmbodimentNarrator = "narrator";
}
