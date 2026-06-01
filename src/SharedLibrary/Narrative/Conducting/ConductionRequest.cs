using System.Collections.Generic;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Script;

namespace SharedLibrary.Narrative.Conducting;

/// <summary>
/// BNOS — input contract for <see cref="ICinematicConductor.ConductAsync"/>.
///
/// <para>
/// Wraps a locked <see cref="NarrativePlan"/> with the supplemental IR slices
/// required to drive every layer 2..8 in a single chokepoint pass per ADR-0012:
/// the conductor topo-schedules the ENG, compiles beats → shots, schedules the
/// conversation, and (optionally) reschedules turns against measured phoneme
/// alignments.
/// </para>
/// <para>
/// All fields are required except <see cref="ConversationGraph"/> (silent plans
/// are allowed) and <see cref="AlignmentsByTurnId"/> (alignments are only
/// available after a VoiceService roundtrip — see Commit 6).
/// </para>
/// </summary>
/// <param name="Plan">The locked <see cref="NarrativePlan"/>. Carries the ENG.</param>
/// <param name="Beats">Ordered beat list spanning <see cref="NarrativePlan.Scenes"/>.</param>
/// <param name="StyleProfileName">Embedded style profile name (e.g. <c>"IndianEpicDrama"</c>).</param>
/// <param name="ConversationGraph">Optional conversation graph; <c>null</c> for silent plans.</param>
/// <param name="AlignmentsByTurnId">Optional measured phoneme alignments keyed by <c>DialogueTurn.Id</c>.</param>
public sealed record ConductionRequest(
    NarrativePlan Plan,
    IReadOnlyList<Beat> Beats,
    string StyleProfileName,
    ConversationGraph? ConversationGraph = null,
    IReadOnlyDictionary<string, AlignedTurn>? AlignmentsByTurnId = null);
