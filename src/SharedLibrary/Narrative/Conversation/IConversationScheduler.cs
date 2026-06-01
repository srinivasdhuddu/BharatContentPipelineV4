namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — Conversation Scheduler.
///
/// Maps a <see cref="ConversationGraph"/> to a wall-clock <see cref="ConversationSchedule"/>
/// by walking turns in topological order, applying each anchor edge's timing rule
/// (see <see cref="ConversationEdgeKind"/>), truncating predecessors on Interrupt,
/// and resolving same-speaker collisions by emotion intensity.
///
/// <para>Implementations MUST be pure: no I/O, no clock, deterministic for identical inputs.</para>
/// </summary>
public interface IConversationScheduler
{
    /// <summary>Compute the schedule for the given graph.</summary>
    ConversationSchedule Schedule(ConversationGraph graph);
}
