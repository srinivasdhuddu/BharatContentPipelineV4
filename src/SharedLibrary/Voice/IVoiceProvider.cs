// Cinema OS — Voice provider abstraction.
// Phase X ships SarvamVoiceProvider (existing, single-speaker arya for English) and
// in A.1 adds IndicTtsVoiceProvider (multi-character — lead / companion / narrator).
// Voice selection is per-character, set on the job, resolved at render time.

namespace SharedLibrary.Voice;

/// <summary>
/// One TTS engine. Implementations: SarvamVoiceProvider, IndicTtsVoiceProvider (A.1),
/// CoquiXttsVoiceProvider (Phase Y voice cloning).
/// </summary>
public interface IVoiceProvider
{
    /// <summary>Stable id used in config and UX (e.g. "sarvam", "indic-tts", "coqui-xtts").</summary>
    string Id { get; }

    /// <summary>Human-readable label for UX.</summary>
    string DisplayName { get; }

    /// <summary>True if this provider is reachable and configured.</summary>
    bool IsAvailable { get; }

    /// <summary>List of voice ids exposed by this provider (e.g. "hero-male-warm", "companion-male-young").</summary>
    IReadOnlyList<VoiceDescriptor> ListVoices();

    /// <summary>
    /// Synthesize a single utterance. Returns WAV bytes (16kHz mono, RIFF) and the actual
    /// duration in seconds — must agree with <see cref="VoiceSynthesisResult.DurationSeconds"/>
    /// per Bug #8 fix (RIFF parsing in VoiceController).
    /// </summary>
    Task<VoiceSynthesisResult> SynthesizeAsync(VoiceSynthesisRequest request, CancellationToken ct);
}

public sealed record VoiceDescriptor(
    string Id,
    string DisplayName,
    string Language,
    string Gender,
    string? CharacterHint = null);

public sealed record VoiceSynthesisRequest(
    string VoiceId,
    string Text,
    string Language,
    double SpeakingRate = 1.0,
    double Pitch = 0.0);

public sealed record VoiceSynthesisResult(
    byte[] WavBytes,
    double DurationSeconds,
    string ProviderId,
    string VoiceId);
