using System.Collections.Generic;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — output of <see cref="IPhonemeAligner.Align"/>.
///
/// Captures the actual measured duration of a spoken turn (rounded UP to whole
/// seconds so it can flow back into integer-seconds upstream IR) plus the raw
/// phoneme list for downstream lip-sync / subtitle services.
/// </summary>
/// <param name="TurnId">FK to <see cref="Conversation.DialogueTurn.Id"/>.</param>
/// <param name="Phonemes">Phoneme stream as returned by the voice service. Already sorted by <c>T</c>.</param>
/// <param name="ActualDurationSeconds">Whole-second duration: <c>ceil(last phoneme end)</c>; &gt; 0.</param>
/// <param name="OriginalDurationSeconds">The turn's authored duration prior to alignment.</param>
/// <param name="DurationDeltaSeconds">ActualDurationSeconds − OriginalDurationSeconds. May be negative.</param>
public sealed record AlignedTurn(
    string TurnId,
    IReadOnlyList<Phoneme> Phonemes,
    int ActualDurationSeconds,
    int OriginalDurationSeconds,
    int DurationDeltaSeconds);
