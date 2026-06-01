namespace SharedLibrary.Intelligence.Priority;

/// <summary>
/// INTEL.5 — resolves an <see cref="AssetPriorityGraph"/> into an
/// <see cref="AssetReadinessSchedule"/> via critical-path analysis.  Single
/// canonical resolver — both the orchestrator (Phase 2 RM/AI) and the
/// HARNESS S07_Adaptive scenario read through this surface.
/// </summary>
public interface IAssetPriorityResolver
{
    AssetReadinessSchedule Resolve(AssetPriorityGraph graph);
}

/// <summary>
/// Default resolver: forward pass for earliest-start, backward pass for
/// latest-start, marks zero-slack nodes as on-critical-path.  Treats
/// dependencies as hard predecessors (`EarliestStart_n = max(EarliestFinish_p)`).
/// Cycles throw <see cref="InvalidOperationException"/>.
/// </summary>
public sealed class CriticalPathResolver : IAssetPriorityResolver
{
    public AssetReadinessSchedule Resolve(AssetPriorityGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var nodes = graph.Nodes;
        if (nodes.Count == 0)
            return new AssetReadinessSchedule(graph.JobId, Array.Empty<AssetReadinessEntry>(), 0f, DateTimeOffset.UtcNow);

        var byKey = nodes.ToDictionary(n => n.AssetKey, StringComparer.Ordinal);
        var topo = TopologicalSort(nodes, byKey);

        // Forward pass — earliest start.
        var earliestStart = new Dictionary<string, float>(StringComparer.Ordinal);
        var earliestFinish = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var n in topo)
        {
            float es = 0f;
            foreach (var depKey in n.DependsOnAssetKeys)
                if (earliestFinish.TryGetValue(depKey, out var ef)) es = Math.Max(es, ef);
            earliestStart[n.AssetKey] = es;
            earliestFinish[n.AssetKey] = es + n.EstimatedFetchSeconds;
        }

        // Backward pass — latest start without delaying EarliestNeededAtSeconds.
        var latestStart = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var n in topo.AsEnumerable().Reverse())
        {
            // Successors that depend on this node.
            var successors = nodes.Where(s => s.DependsOnAssetKeys.Contains(n.AssetKey, StringComparer.Ordinal)).ToList();
            float lf;
            if (successors.Count == 0)
                lf = n.EarliestNeededAtSeconds;
            else
                lf = successors.Min(s => latestStart[s.AssetKey]);
            latestStart[n.AssetKey] = lf - n.EstimatedFetchSeconds;
        }

        // Build entries + identify critical-path readiness time across Critical-tier nodes.
        var entries = nodes.Select(n =>
        {
            var es = earliestStart[n.AssetKey];
            var ls = latestStart[n.AssetKey];
            var slack = ls - es;
            return new AssetReadinessEntry(
                n.AssetKey, n.Tier, es, ls, Math.Max(0f, slack),
                IsOnCriticalPath: slack <= 0.001f);
        }).ToList();

        var criticalReady = nodes.Where(n => n.Tier == AssetTier.Critical)
                                 .Select(n => earliestFinish[n.AssetKey])
                                 .DefaultIfEmpty(0f)
                                 .Max();

        return new AssetReadinessSchedule(graph.JobId, entries, criticalReady, DateTimeOffset.UtcNow);
    }

    private static List<AssetPriorityNode> TopologicalSort(
        IReadOnlyList<AssetPriorityNode> nodes,
        Dictionary<string, AssetPriorityNode> byKey)
    {
        var result = new List<AssetPriorityNode>(nodes.Count);
        var visited = new Dictionary<string, byte>(StringComparer.Ordinal); // 0=temp, 1=done
        foreach (var n in nodes) Visit(n, byKey, visited, result);
        return result;
    }

    private static void Visit(
        AssetPriorityNode node,
        Dictionary<string, AssetPriorityNode> byKey,
        Dictionary<string, byte> visited,
        List<AssetPriorityNode> result)
    {
        if (visited.TryGetValue(node.AssetKey, out var mark))
        {
            if (mark == 0) throw new InvalidOperationException($"Cycle in asset priority graph at '{node.AssetKey}'.");
            return;
        }
        visited[node.AssetKey] = 0;
        foreach (var depKey in node.DependsOnAssetKeys)
            if (byKey.TryGetValue(depKey, out var dep)) Visit(dep, byKey, visited, result);
        visited[node.AssetKey] = 1;
        result.Add(node);
    }
}
