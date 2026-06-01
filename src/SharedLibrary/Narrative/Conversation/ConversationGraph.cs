using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — root aggregate for a Conversation IR.
///
/// Construct only via <see cref="Create"/>, which validates:
/// <list type="bullet">
///   <item>All turn ids are unique and non-empty.</item>
///   <item>All edge endpoints reference existing turns; no self-loops.</item>
///   <item>Each turn has at most ONE inbound edge (its anchor).</item>
///   <item>The induced anchor-edge graph is acyclic.</item>
///   <item>Per-edge offset bounds are honoured (Reaction &gt;= 0; Overlap/Interrupt 0 &lt; offset &lt; From.Duration).</item>
/// </list>
/// </summary>
public sealed record ConversationGraph
{
    public IReadOnlyList<DialogueTurn> Turns { get; }
    public IReadOnlyList<ConversationEdge> Edges { get; }

    private ConversationGraph(IReadOnlyList<DialogueTurn> turns, IReadOnlyList<ConversationEdge> edges)
    {
        Turns = turns;
        Edges = edges;
    }

    /// <summary>Validate inputs and build a <see cref="ConversationGraph"/>.</summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">Validation failed (id collision, dangling FK, multi-anchor, cycle, offset OOB).</exception>
    public static ConversationGraph Create(
        IReadOnlyList<DialogueTurn> turns,
        IReadOnlyList<ConversationEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(turns);
        ArgumentNullException.ThrowIfNull(edges);

        var byId = new Dictionary<string, DialogueTurn>(StringComparer.Ordinal);
        foreach (var t in turns)
        {
            if (t is null) throw new ArgumentException("Null turn entry.", nameof(turns));
            if (string.IsNullOrWhiteSpace(t.Id)) throw new ArgumentException("Turn id must be non-empty.", nameof(turns));
            if (string.IsNullOrWhiteSpace(t.SpeakerCharacterId)) throw new ArgumentException($"Turn '{t.Id}' SpeakerCharacterId must be non-empty.", nameof(turns));
            if (t.DurationSeconds <= 0) throw new ArgumentException($"Turn '{t.Id}' DurationSeconds must be > 0.", nameof(turns));
            if (!double.IsFinite(t.EmotionIntensity) || t.EmotionIntensity < 0.0 || t.EmotionIntensity > 1.0)
                throw new ArgumentException($"Turn '{t.Id}' EmotionIntensity must be in [0,1].", nameof(turns));
            if (!byId.TryAdd(t.Id, t))
                throw new ArgumentException($"Duplicate turn id '{t.Id}'.", nameof(turns));
        }

        var inbound = new Dictionary<string, ConversationEdge>(StringComparer.Ordinal);
        foreach (var e in edges)
        {
            if (e is null) throw new ArgumentException("Null edge entry.", nameof(edges));
            if (string.Equals(e.FromTurnId, e.ToTurnId, StringComparison.Ordinal))
                throw new ArgumentException($"Self-loop edge on turn '{e.FromTurnId}'.", nameof(edges));
            if (!byId.TryGetValue(e.FromTurnId, out var from))
                throw new ArgumentException($"Edge FromTurnId '{e.FromTurnId}' references unknown turn.", nameof(edges));
            if (!byId.ContainsKey(e.ToTurnId))
                throw new ArgumentException($"Edge ToTurnId '{e.ToTurnId}' references unknown turn.", nameof(edges));
            if (inbound.ContainsKey(e.ToTurnId))
                throw new ArgumentException($"Turn '{e.ToTurnId}' has more than one inbound edge.", nameof(edges));

            ValidateOffset(e, from);
            inbound.Add(e.ToTurnId, e);
        }

        EnsureAcyclic(byId.Keys, inbound);

        return new ConversationGraph(turns, edges);
    }

    private static void ValidateOffset(ConversationEdge edge, DialogueTurn from)
    {
        switch (edge.Kind)
        {
            case ConversationEdgeKind.Sequential:
                // Offset ignored.
                break;
            case ConversationEdgeKind.Reaction:
                if (edge.OffsetSeconds < 0)
                    throw new ArgumentException($"Reaction edge '{edge.FromTurnId}->{edge.ToTurnId}' OffsetSeconds must be >= 0.", nameof(edge));
                break;
            case ConversationEdgeKind.Overlap:
            case ConversationEdgeKind.Interrupt:
                if (edge.OffsetSeconds <= 0 || edge.OffsetSeconds >= from.DurationSeconds)
                    throw new ArgumentException(
                        $"{edge.Kind} edge '{edge.FromTurnId}->{edge.ToTurnId}' OffsetSeconds must satisfy 0 < {edge.OffsetSeconds} < From.DurationSeconds ({from.DurationSeconds}).",
                        nameof(edge));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(edge), $"Unknown edge kind '{edge.Kind}'.");
        }
    }

    private static void EnsureAcyclic(IEnumerable<string> turnIds, Dictionary<string, ConversationEdge> inbound)
    {
        // Walk inbound chain from each turn; max depth = turn count.
        var ids = turnIds.ToArray();
        var max = ids.Length + 1;
        foreach (var start in ids)
        {
            var current = start;
            for (var i = 0; i < max; i++)
            {
                if (!inbound.TryGetValue(current, out var e)) break;
                current = e.FromTurnId;
                if (string.Equals(current, start, StringComparison.Ordinal))
                    throw new ArgumentException($"Cycle detected in conversation graph involving turn '{start}'.", nameof(inbound));
            }
        }
    }
}
