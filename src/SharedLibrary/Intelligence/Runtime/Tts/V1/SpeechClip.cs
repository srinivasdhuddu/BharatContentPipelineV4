// Phase A3 (REAL_CINEMA_OS_LOCK_PLAN) — Speech clip schema.
//
// A SpeechClip is the signed deterministic envelope of one TTS utterance.
// We do NOT inline the PCM bytes inside the signed record (binary blobs
// destroy canonical JSON determinism). Instead we hash the PCM and
// inline a frame-aligned int-thousandths amplitude envelope — which is
// exactly what Phase A2 LipSync consumes.
//
// Determinism contract:
//   - SampleRateHz, SampleCount, Channels, FramesPerSecond all int.
//   - EnvelopeThousandths length == FrameCount; each entry in [0..1000].
//   - PCM-bytes are hashed (Blake2b-256) and the hash lives in the
//     signed record; the bytes themselves travel beside the JSON.
//
// Ns: cinema.rcos.runtime.tts

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public enum SpeechClipStatus
{
    SynthesisedByRealPiper,
    PiperNotAvailableDeterministicPlaceholder,
}

public sealed record SpeechClip(
    string Schema,
    string JobId,
    string ClipId,
    string Text,
    string VoiceName,
    string LanguageTag,
    int SampleRateHz,
    int Channels,
    int SampleCount,
    int FramesPerSecond,
    int FrameCount,
    ImmutableArray<int> EnvelopeThousandths,
    string AudioBytesHashBlake2b,
    long AudioByteLength,
    string PiperVersionLine,
    SpeechClipStatus Status,
    string ProducedAtUtcIso,
    string SeedHashBlake2b,
    string ClipHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.runtime.tts.speechclip.v1";
    public int DurationMillis =>
        SampleRateHz <= 0 ? 0 : (int)((long)SampleCount * 1000L / SampleRateHz);
}
