namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — atomic phoneme observation in a TTS-aligned timeline.
///
/// <para>
/// Wire shape mirrors the <c>POST /api/voice/phonemes</c> response: <c>{p, t, d}</c>
/// — phoneme symbol, start time (seconds), duration (seconds). Sub-second resolution
/// is required so we use <see cref="double"/> here even though all upstream IR works in
/// integer seconds; alignment quantises back to integers when applied to a <see cref="DialogueTurn"/>.
/// </para>
/// </summary>
/// <param name="P">Phoneme symbol (e.g. <c>"AH"</c>, <c>"K"</c>, <c>"_"</c> for silence).</param>
/// <param name="T">Start time of this phoneme within the spoken turn, seconds. &gt;= 0.</param>
/// <param name="DurationSeconds">Duration of this phoneme in seconds. &gt; 0.</param>
public sealed record Phoneme(string P, double T, double DurationSeconds);
