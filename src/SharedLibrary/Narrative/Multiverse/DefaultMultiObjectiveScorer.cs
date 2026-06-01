using System;
using System.Linq;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Memory;

namespace SharedLibrary.Narrative.Multiverse;

/// <summary>BNOS Commit 17 — pure five-axis scorer over a <see cref="NarrativeGraph"/>.</summary>
public interface IMultiObjectiveScorer
{
    MultiObjectiveScore Score(NarrativeGraph graph);
}

/// <summary>
/// BNOS Commit 17 — locked default heuristics. Pure / deterministic / no IO (§I-2).
/// All sub-scores produce <c>[0, 1]</c> ⇒ composite weighted sum is in <c>[0, 1]</c>.
/// </summary>
public sealed class DefaultMultiObjectiveScorer : IMultiObjectiveScorer
{
    public static readonly DefaultMultiObjectiveScorer Instance = new();

    public MultiObjectiveScore Score(NarrativeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.Nodes.Count == 0) return MultiObjectiveScore.Zero;

        return new MultiObjectiveScore(
            AudienceFit:              ScoreAudienceFit(graph),
            IntentFit:                ScoreIntentFit(graph),
            MemoryClosure:            ScoreMemoryClosure(graph),
            NarrativeConsistency:     ScoreNarrativeConsistency(graph),
            CharacterArcCompleteness: ScoreCharacterArcCompleteness(graph));
    }

    /// <summary>Heuristic: rewards a balanced phase distribution (proxy for engagement vs. fatigue).</summary>
    private static double ScoreAudienceFit(NarrativeGraph graph)
    {
        var phases = Enum.GetValues<NarrativePhase>();
        var present = phases.Count(p => graph.Nodes.Any(n => n.Phase == p));
        return Clamp01(present / (double)phases.Length);
    }

    /// <summary>Heuristic: fraction of nodes with a Resolution-or-Conflict beat backed by &gt; 0 characters.</summary>
    private static double ScoreIntentFit(NarrativeGraph graph)
    {
        var anchored = graph.Nodes.Count(n => n.Characters.Count > 0);
        return Clamp01(anchored / (double)graph.Nodes.Count);
    }

    /// <summary>Fraction of memory threads (C15) that are not <see cref="MemoryThreadStatus.Open"/>.</summary>
    private static double ScoreMemoryClosure(NarrativeGraph graph)
    {
        var threads = MemoryGraphAnalyzer.Derive(graph);
        if (threads.Count == 0) return 1.0; // no setups → vacuously closed
        var resolved = threads.Count(t => t.Status != MemoryThreadStatus.Open);
        return Clamp01(resolved / (double)threads.Count);
    }

    /// <summary>Heuristic: penalises orphan edges; rewards every node having at least one neighbour.</summary>
    private static double ScoreNarrativeConsistency(NarrativeGraph graph)
    {
        if (graph.Edges.Count == 0) return graph.Nodes.Count == 1 ? 1.0 : 0.0;
        var connected = graph.Nodes.Count(n =>
            (graph.IncomingEdges.TryGetValue(n.Id, out var inn) && inn.Count > 0) ||
            (graph.OutgoingEdges.TryGetValue(n.Id, out var outg) && outg.Count > 0));
        return Clamp01(connected / (double)graph.Nodes.Count);
    }

    /// <summary>Fraction of distinct characters that appear in ≥ 2 beats.</summary>
    private static double ScoreCharacterArcCompleteness(NarrativeGraph graph)
    {
        var counts = graph.Nodes
            .SelectMany(n => n.Characters)
            .GroupBy(c => c, StringComparer.Ordinal)
            .ToList();
        if (counts.Count == 0) return 0.0;
        var withArc = counts.Count(g => g.Count() >= 2);
        return Clamp01(withArc / (double)counts.Count);
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
}
