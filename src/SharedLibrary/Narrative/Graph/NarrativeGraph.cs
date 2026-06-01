using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — the Executable Narrative Graph itself.
///
/// A directed graph (DAG by contract — cycles throw at construction)
/// of <see cref="NarrativeNode"/>s connected by <see cref="NarrativeEdge"/>s.
/// </summary>
/// <remarks>
/// Construction is validating: duplicate ids, dangling edge endpoints, cycles
/// all throw. This guarantees every <c>NarrativeGraph</c> instance the rest of
/// the system sees is structurally sound.
/// </remarks>
public sealed class NarrativeGraph
{
    public IReadOnlyList<NarrativeNode> Nodes { get; }
    public IReadOnlyList<NarrativeEdge> Edges { get; }
    public IReadOnlyDictionary<string, NarrativeNode> NodeById { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<NarrativeEdge>> OutgoingEdges { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<NarrativeEdge>> IncomingEdges { get; }

    public NarrativeGraph(IEnumerable<NarrativeNode> nodes, IEnumerable<NarrativeEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(edges);

        // Deterministic ordering — sort by id so the same input always produces the same graph.
        Nodes = nodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToList().AsReadOnly();
        Edges = edges
            .OrderBy(e => e.FromNodeId, StringComparer.Ordinal)
            .ThenBy(e => e.ToNodeId, StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();

        // Validation: unique ids.
        var byId = new Dictionary<string, NarrativeNode>(StringComparer.Ordinal);
        foreach (var n in Nodes)
        {
            if (string.IsNullOrWhiteSpace(n.Id))
                throw new ArgumentException("NarrativeNode.Id must be non-empty.", nameof(nodes));
            if (n.DurationSeconds <= 0)
                throw new ArgumentException(
                    $"NarrativeNode '{n.Id}' has non-positive DurationSeconds={n.DurationSeconds}.", nameof(nodes));
            if (!byId.TryAdd(n.Id, n))
                throw new ArgumentException(
                    $"Duplicate NarrativeNode.Id '{n.Id}'.", nameof(nodes));
        }
        NodeById = byId;

        // Validation: edge endpoints exist.
        foreach (var e in Edges)
        {
            if (!NodeById.ContainsKey(e.FromNodeId))
                throw new ArgumentException(
                    $"NarrativeEdge '{e.FromNodeId}->{e.ToNodeId}' references unknown FromNodeId.", nameof(edges));
            if (!NodeById.ContainsKey(e.ToNodeId))
                throw new ArgumentException(
                    $"NarrativeEdge '{e.FromNodeId}->{e.ToNodeId}' references unknown ToNodeId.", nameof(edges));
            if (string.Equals(e.FromNodeId, e.ToNodeId, StringComparison.Ordinal))
                throw new ArgumentException(
                    $"NarrativeEdge cannot self-loop: '{e.FromNodeId}->{e.ToNodeId}'.", nameof(edges));
        }

        // Build adjacency.
        var outgoing = new Dictionary<string, List<NarrativeEdge>>(StringComparer.Ordinal);
        var incoming = new Dictionary<string, List<NarrativeEdge>>(StringComparer.Ordinal);
        foreach (var n in Nodes)
        {
            outgoing[n.Id] = new List<NarrativeEdge>();
            incoming[n.Id] = new List<NarrativeEdge>();
        }
        foreach (var e in Edges)
        {
            outgoing[e.FromNodeId].Add(e);
            incoming[e.ToNodeId].Add(e);
        }
        OutgoingEdges = outgoing.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<NarrativeEdge>)kv.Value.AsReadOnly(),
            StringComparer.Ordinal);
        IncomingEdges = incoming.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<NarrativeEdge>)kv.Value.AsReadOnly(),
            StringComparer.Ordinal);

        // Validation: no cycles. A DAG is required.
        EnsureAcyclic();
    }

    /// <summary>
    /// True iff the node has no incoming hard edges (i.e. is a graph entry point).
    /// </summary>
    public bool IsRoot(string nodeId) =>
        IncomingEdges[nodeId].All(e => e.Dependency != DependencyKind.Hard);

    /// <summary>The set of root nodes (sorted by id, deterministic).</summary>
    public IReadOnlyList<NarrativeNode> Roots =>
        Nodes.Where(n => IsRoot(n.Id))
             .OrderBy(n => n.Id, StringComparer.Ordinal)
             .ToList()
             .AsReadOnly();

    private void EnsureAcyclic()
    {
        // Iterative DFS with three-colour marking.
        const int White = 0, Gray = 1, Black = 2;
        var colour = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var n in Nodes) colour[n.Id] = White;

        foreach (var start in Nodes)
        {
            if (colour[start.Id] != White) continue;
            var stack = new Stack<(string id, IEnumerator<NarrativeEdge> outIter)>();
            colour[start.Id] = Gray;
            stack.Push((start.Id, OutgoingEdges[start.Id].GetEnumerator()));

            while (stack.Count > 0)
            {
                var (id, iter) = stack.Peek();
                if (iter.MoveNext())
                {
                    var next = iter.Current.ToNodeId;
                    if (colour[next] == Gray)
                        throw new ArgumentException(
                            $"NarrativeGraph contains a cycle through node '{next}' (entered via '{id}'). " +
                            "BNOS forbids cycles in the base ENG; conditional re-entry is modelled with EdgeKind/Dependency, not back-edges.",
                            nameof(Edges));
                    if (colour[next] == White)
                    {
                        colour[next] = Gray;
                        stack.Push((next, OutgoingEdges[next].GetEnumerator()));
                    }
                }
                else
                {
                    colour[id] = Black;
                    stack.Pop();
                }
            }
        }
    }
}
