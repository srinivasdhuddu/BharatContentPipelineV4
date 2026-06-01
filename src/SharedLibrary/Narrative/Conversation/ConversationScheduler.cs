using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — default deterministic <see cref="IConversationScheduler"/>.
///
/// <para><b>Algorithm:</b></para>
/// <list type="number">
///   <item>Topologically order turns by anchor edges (roots first; ties broken by lexicographic <c>TurnId</c>).</item>
///   <item>For each turn in topo order:
///     <list type="bullet">
///       <item><b>Root</b> (no inbound edge): <c>start = 0</c>.</item>
///       <item><b>Sequential</b>: <c>start = From.End</c>.</item>
///       <item><b>Reaction(offset)</b>: <c>start = From.End + offset</c>.</item>
///       <item><b>Overlap(offset)</b>: <c>start = From.Start + offset</c>.</item>
///       <item><b>Interrupt(offset)</b>: <c>start = From.Start + offset</c> AND <c>From.Duration</c> is truncated to <c>offset</c> (so From.End == this.Start).</item>
///     </list>
///   </item>
///   <item>End = Start + Duration. Initial Duration = turn's authored DurationSeconds.</item>
///   <item><b>Same-speaker collision pass</b>: group emitted turns by <c>SpeakerCharacterId</c>;
///         walk each group ordered by <c>(Start, TurnId)</c>; if a turn would overlap with
///         the prior turn for the same speaker, the lower-<c>EmotionIntensity</c> one is shifted to start
///         at the higher one's End. Tie-break on intensity by lexicographic <c>TurnId</c> (lower id wins).</item>
///   <item>Output sorted by <c>(Start, TurnId)</c> for stability.</item>
/// </list>
/// <para>Pure, deterministic, allocation-light. Same graph → same schedule, every time.</para>
/// </summary>
public sealed class ConversationScheduler : IConversationScheduler
{
    /// <summary>Singleton — the scheduler holds no state.</summary>
    public static readonly ConversationScheduler Instance = new();

    /// <inheritdoc />
    public ConversationSchedule Schedule(ConversationGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        var byId = graph.Turns.ToDictionary(t => t.Id, StringComparer.Ordinal);
        var inbound = graph.Edges.ToDictionary(e => e.ToTurnId, StringComparer.Ordinal);

        // Topological order: walk anchor chain from each turn back to root, memoise depth.
        var depth = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var t in graph.Turns) depth[t.Id] = ComputeDepth(t.Id, inbound, depth);

        var order = graph.Turns
            .OrderBy(t => depth[t.Id])
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .ToArray();

        // Mutable per-turn state during scheduling.
        var startById   = new Dictionary<string, int>(StringComparer.Ordinal);
        var durationById = new Dictionary<string, int>(StringComparer.Ordinal);
        var truncated   = new HashSet<string>(StringComparer.Ordinal);

        foreach (var t in order)
        {
            if (!inbound.TryGetValue(t.Id, out var anchor))
            {
                startById[t.Id] = 0;
                durationById[t.Id] = t.DurationSeconds;
                continue;
            }

            var fromStart = startById[anchor.FromTurnId];
            var fromDur   = durationById[anchor.FromTurnId];
            var fromEnd   = fromStart + fromDur;

            int start;
            switch (anchor.Kind)
            {
                case ConversationEdgeKind.Sequential:
                    start = fromEnd;
                    break;
                case ConversationEdgeKind.Reaction:
                    start = fromEnd + anchor.OffsetSeconds;
                    break;
                case ConversationEdgeKind.Overlap:
                    start = fromStart + anchor.OffsetSeconds;
                    break;
                case ConversationEdgeKind.Interrupt:
                    start = fromStart + anchor.OffsetSeconds;
                    durationById[anchor.FromTurnId] = anchor.OffsetSeconds; // truncate predecessor
                    truncated.Add(anchor.FromTurnId);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown edge kind '{anchor.Kind}'.");
            }

            startById[t.Id] = start;
            durationById[t.Id] = t.DurationSeconds;
        }

        // Same-speaker collision resolution.
        var shifted = ResolveSameSpeakerCollisions(graph.Turns, startById, durationById, byId);

        // Emit sorted output.
        var emitted = graph.Turns
            .Select(t => new ScheduledTurn(
                TurnId: t.Id,
                SpeakerCharacterId: t.SpeakerCharacterId,
                StartSeconds: startById[t.Id],
                DurationSeconds: durationById[t.Id],
                EndSeconds: startById[t.Id] + durationById[t.Id],
                OriginalDurationSeconds: t.DurationSeconds,
                WasTruncated: truncated.Contains(t.Id),
                WasShiftedForCollision: shifted.Contains(t.Id)))
            .OrderBy(s => s.StartSeconds)
            .ThenBy(s => s.TurnId, StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();

        return new ConversationSchedule(emitted);
    }

    private static int ComputeDepth(string id, Dictionary<string, ConversationEdge> inbound, Dictionary<string, int> memo)
    {
        if (memo.TryGetValue(id, out var d)) return d;
        if (!inbound.TryGetValue(id, out var e)) { memo[id] = 0; return 0; }
        var depth = ComputeDepth(e.FromTurnId, inbound, memo) + 1;
        memo[id] = depth;
        return depth;
    }

    private static HashSet<string> ResolveSameSpeakerCollisions(
        IReadOnlyList<DialogueTurn> turns,
        Dictionary<string, int> startById,
        Dictionary<string, int> durationById,
        Dictionary<string, DialogueTurn> byId)
    {
        var shifted = new HashSet<string>(StringComparer.Ordinal);

        // Iterate to a fixed point. Per pass: for each speaker group, walk in (start, id) order
        // and resolve any prior/this overlap by deferring the lower-intensity turn.
        for (var pass = 0; pass < turns.Count + 1; pass++)
        {
            var changed = false;
            var bySpeaker = turns
                .GroupBy(t => t.SpeakerCharacterId, StringComparer.Ordinal)
                .Select(g => g
                    .OrderBy(t => startById[t.Id])
                    .ThenBy(t => t.Id, StringComparer.Ordinal)
                    .ToArray());

            foreach (var group in bySpeaker)
            {
                for (var i = 1; i < group.Length; i++)
                {
                    var a = group[i - 1];
                    var b = group[i];
                    var aEnd = startById[a.Id] + durationById[a.Id];
                    var bStart = startById[b.Id];
                    if (bStart >= aEnd) continue;

                    // Collision. Higher EmotionIntensity wins; tie-break by lower TurnId.
                    var loser = WinnerLoser(a, b);
                    var winner = ReferenceEquals(loser, a) ? b : a;

                    var winnerEnd = startById[winner.Id] + durationById[winner.Id];
                    var newLoserStart = winnerEnd;
                    if (startById[loser.Id] != newLoserStart)
                    {
                        startById[loser.Id] = newLoserStart;
                        shifted.Add(loser.Id);
                        changed = true;
                    }
                }
            }

            if (!changed) break;
        }

        return shifted;
    }

    private static DialogueTurn WinnerLoser(DialogueTurn a, DialogueTurn b)
    {
        // Returns the LOSER (the one to shift).
        if (a.EmotionIntensity > b.EmotionIntensity) return b;
        if (b.EmotionIntensity > a.EmotionIntensity) return a;
        // Tie-break: lower id wins (so higher id loses).
        return string.CompareOrdinal(a.Id, b.Id) < 0 ? b : a;
    }
}
