using System.Collections.Generic;

namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — single emitted row in a <see cref="ConversationSchedule"/>.
///
/// Captures the scheduler's decisions (start time, possible truncation due to an
/// Interrupt edge, possible shift due to same-speaker collision) so downstream
/// services can render & audit deterministically.
/// </summary>
/// <param name="TurnId">Source <see cref="DialogueTurn.Id"/>.</param>
/// <param name="SpeakerCharacterId">Carried through for convenience.</param>
/// <param name="StartSeconds">Wall-clock start (seconds).</param>
/// <param name="DurationSeconds">Effective duration (may be truncated below the turn's natural duration).</param>
/// <param name="EndSeconds">StartSeconds + DurationSeconds.</param>
/// <param name="OriginalDurationSeconds">The turn's authored duration before any scheduler adjustment.</param>
/// <param name="WasTruncated">True if an Interrupt edge cut this turn short.</param>
/// <param name="WasShiftedForCollision">True if same-speaker collision resolution moved the start.</param>
public sealed record ScheduledTurn(
    string TurnId,
    string SpeakerCharacterId,
    int StartSeconds,
    int DurationSeconds,
    int EndSeconds,
    int OriginalDurationSeconds,
    bool WasTruncated,
    bool WasShiftedForCollision);

/// <summary>
/// BNOS Layer 7 — output of <see cref="IConversationScheduler"/>.
///
/// Sorted by <see cref="ScheduledTurn.StartSeconds"/> ascending, then
/// <see cref="ScheduledTurn.TurnId"/> ascending — stable / deterministic.
/// </summary>
public sealed record ConversationSchedule(IReadOnlyList<ScheduledTurn> Turns);
