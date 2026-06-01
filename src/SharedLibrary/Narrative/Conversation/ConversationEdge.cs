namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — a directed edge between two <see cref="DialogueTurn"/>s.
///
/// Each turn has at most ONE inbound edge (its "anchor"). Roots have no inbound
/// edge and start at t=0. <see cref="OffsetSeconds"/> meaning depends on <see cref="Kind"/>;
/// see <see cref="ConversationEdgeKind"/> for the timing table.
/// </summary>
/// <param name="FromTurnId">Predecessor turn id.</param>
/// <param name="ToTurnId">Successor turn id.</param>
/// <param name="Kind">Edge kind — drives the scheduling rule.</param>
/// <param name="OffsetSeconds">Edge-kind-specific offset (see kind docs).</param>
public sealed record ConversationEdge(
    string FromTurnId,
    string ToTurnId,
    ConversationEdgeKind Kind,
    int OffsetSeconds = 0);
