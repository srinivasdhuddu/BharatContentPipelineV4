using System.Collections.Generic;
using SharedLibrary.Narrative.Conversation;

namespace SharedLibrary.Narrative.Audio;

/// <summary>
/// BNOS Layer 8 — phoneme aligner.
///
/// <para>
/// Maps a <see cref="DialogueTurn"/> + its measured phoneme stream to an
/// <see cref="AlignedTurn"/> whose <c>ActualDurationSeconds</c> can be plumbed
/// back into the conversation IR. Reschedules the conversation graph by
/// substituting each turn's authored <c>DurationSeconds</c> with the aligned
/// (measured) duration so downstream <see cref="IConversationScheduler"/>
/// runs produce phoneme-true wall-clock times.
/// </para>
/// <para>Implementations MUST be pure: no I/O, no clock, deterministic for identical inputs.</para>
/// </summary>
public interface IPhonemeAligner
{
    /// <summary>Compute the aligned-duration record for a single turn.</summary>
    /// <exception cref="System.ArgumentException">Phonemes empty or malformed (negative t / non-monotonic).</exception>
    AlignedTurn Align(DialogueTurn turn, IReadOnlyList<Phoneme> phonemes);

    /// <summary>
    /// Returns a new list of <see cref="DialogueTurn"/>s whose <c>DurationSeconds</c> is replaced
    /// by the aligned duration whenever an alignment is supplied. Turns missing from
    /// <paramref name="alignmentsByTurnId"/> are returned unchanged.
    /// </summary>
    IReadOnlyList<DialogueTurn> ApplyAlignmentsToTurns(
        IReadOnlyList<DialogueTurn> turns,
        IReadOnlyDictionary<string, AlignedTurn> alignmentsByTurnId);
}
