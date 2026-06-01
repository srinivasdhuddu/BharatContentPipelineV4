using System.Collections.Generic;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — deterministic phoneme generator.
///
/// <para>
/// Mock / stand-in for a real ASR-based phoneme aligner: given text + a target
/// duration + language, returns a phoneme stream that exactly fills the target
/// duration (deterministic for identical inputs). Used by the VoiceService
/// <c>POST /api/voice/phonemes</c> endpoint to ship a stable contract before the
/// real model is wired in.
/// </para>
/// <para>Pure: no I/O, no clock, no random. Same inputs → same output.</para>
/// </summary>
public interface IDeterministicPhonemeGenerator
{
    /// <summary>
    /// Generate phonemes for <paramref name="text"/> filling exactly
    /// <paramref name="targetDurationSeconds"/> seconds.
    /// </summary>
    /// <param name="text">Spoken text. May be empty (empty list returned).</param>
    /// <param name="targetDurationSeconds">Total duration to fill. Must be &gt; 0.</param>
    /// <param name="language">BCP-47-ish language tag (e.g. <c>"en-IN"</c>, <c>"hi-IN"</c>). Currently unused but reserved.</param>
    IReadOnlyList<Phoneme> Generate(string text, double targetDurationSeconds, string language);
}
