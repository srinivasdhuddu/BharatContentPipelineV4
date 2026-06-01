using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SharedLibrary.Narrative.Graph;

namespace SharedLibrary.Narrative.Memory;

/// <summary>
/// BNOS Commit 15 — pure derivation of <see cref="MemoryThread"/> instances from a
/// <see cref="NarrativeGraph"/>'s tag conventions.
///
/// <para>
/// Walks <see cref="NarrativeGraph.Nodes"/> in topological order (Kahn's
/// algorithm with deterministic id-tie-breaking) — <c>NarrativeGraph</c> sorts
/// its node list by id for determinism, so we must reconstruct the
/// authoring/causal order from the edges. For each node:
/// </para>
/// <list type="bullet">
///   <item>If it carries a <c>memory.setup</c> tag, open a new thread.</item>
///   <item>If it carries a <c>memory.payoff</c> tag matching an open thread, resolve that thread.</item>
/// </list>
/// <para>
/// Pure / deterministic / no IO (§I-2). Same graph in ⇒ same threads out.
/// </para>
/// </summary>
public static class MemoryGraphAnalyzer
{
    /// <summary>
    /// Returns the memory ledger derived from <paramref name="graph"/>. Threads
    /// remain <see cref="MemoryThreadStatus.Open"/> if no matching payoff tag
    /// is found downstream.
    /// </summary>
    public static IReadOnlyList<MemoryThread> Derive(NarrativeGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        var ledger = new List<MemoryThread>();
        var openByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var elapsed = 0;

        foreach (var node in TopologicalOrder(graph))
        {
            var tags = node.Payload.Tags;

            if (tags is not null && tags.TryGetValue(MemoryThreadKeys.Setup, out var setupName)
                && !string.IsNullOrWhiteSpace(setupName)
                && !openByName.ContainsKey(setupName))
            {
                int? window = null;
                if (tags.TryGetValue(MemoryThreadKeys.WindowSeconds, out var w)
                    && int.TryParse(w, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    && parsed > 0)
                {
                    window = parsed;
                }
                ledger.Add(MemoryThread.OpenAt(setupName, node.Id, elapsed, window));
                openByName[setupName] = ledger.Count - 1;
            }

            if (tags is not null && tags.TryGetValue(MemoryThreadKeys.Payoff, out var payoffName)
                && !string.IsNullOrWhiteSpace(payoffName)
                && openByName.TryGetValue(payoffName, out var idx))
            {
                ledger[idx] = ledger[idx].ResolvedAt(node.Id);
                openByName.Remove(payoffName);
            }

            elapsed += node.DurationSeconds;
        }

        return ledger;
    }

    /// <summary>
    /// Kahn's topological sort with deterministic id-tie-breaking. Disconnected
    /// roots are visited in id order; ties at every level resolved the same way.
    /// </summary>
    private static IEnumerable<NarrativeNode> TopologicalOrder(NarrativeGraph graph)
    {
        var inDegree = graph.Nodes.ToDictionary(n => n.Id, n => graph.IncomingEdges[n.Id].Count, StringComparer.Ordinal);
        // Min-heap keyed by id (we use SortedSet for determinism).
        var ready = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var n in graph.Nodes)
            if (inDegree[n.Id] == 0) ready.Add(n.Id);

        while (ready.Count > 0)
        {
            var nextId = ready.Min!;
            ready.Remove(nextId);
            yield return graph.NodeById[nextId];

            foreach (var e in graph.OutgoingEdges[nextId])
            {
                if (--inDegree[e.ToNodeId] == 0) ready.Add(e.ToNodeId);
            }
        }
    }
}

