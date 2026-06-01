namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — taxonomy of edges in a <see cref="ConversationGraph"/>.
///
/// <para>Each edge has a direction (From → To) and a kind that decides when the
/// "To" turn fires relative to the "From" turn:</para>
/// <list type="table">
///   <listheader><term>Kind</term><description>To.Start = …</description></listheader>
///   <item><term><see cref="Sequential"/></term><description><c>From.End</c></description></item>
///   <item><term><see cref="Reaction"/></term><description><c>From.End + OffsetSeconds</c> (gap)</description></item>
///   <item><term><see cref="Overlap"/></term><description><c>From.Start + OffsetSeconds</c> (both keep their natural durations)</description></item>
///   <item><term><see cref="Interrupt"/></term><description><c>From.Start + OffsetSeconds</c> (From is truncated to end at To.Start)</description></item>
/// </list>
/// </summary>
public enum ConversationEdgeKind
{
    /// <summary>To starts exactly when From ends.</summary>
    Sequential = 0,

    /// <summary>To starts after From ends with a gap of OffsetSeconds (must be &gt;= 0).</summary>
    Reaction = 1,

    /// <summary>To starts inside From (OffsetSeconds &gt; 0, &lt; From.Duration). Both turns play in parallel.</summary>
    Overlap = 2,

    /// <summary>To starts inside From and From is truncated to end at To.Start (OffsetSeconds &gt; 0, &lt; From.Duration).</summary>
    Interrupt = 3,
}
