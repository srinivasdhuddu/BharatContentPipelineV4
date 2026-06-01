// ============================================================================
// CriticalPathProjector — Innovation 5.9ax
// ============================================================================
// 72ND FUSION. The CRITICAL-PATH axis. Given a DAG of activities each
// with a non-negative duration, project the critical path: the longest
// total-duration path from any source (no preds) to any sink (no succs).
//
// Algorithm — CPM forward pass:
//   1. Topological order (Kahn).
//   2. earliestFinish[n] = duration[n] + max(earliestFinish[pred]) (0 if none).
//   3. Track parent links to reconstruct path; tie-break by node name asc.
//   4. Pick sink with max earliestFinish, walk parents back to source.
//
// If a cycle is present, throws ArgumentException — caller should run
// DependencyGraphAnalyzer first.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Activity(string Name, double Duration)
{
    public string Name { get; } = Validate(Name, Duration);

    private static string Validate(string name, double duration)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name required.", nameof(name));
        if (!(duration >= 0))
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be >= 0.");
        return name;
    }
}

public sealed record CriticalPathReport(
    int ActivityCount,
    double TotalDuration,
    IReadOnlyList<string> CriticalPath,
    IReadOnlyDictionary<string, double> EarliestFinish,
    string Reason);

public static class CriticalPathProjector
{
    private const string Ns = "VL.cog.criticalpath";

    public static CriticalPathReport Project(IEnumerable<Activity> activities, IEnumerable<GraphEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(activities);
        ArgumentNullException.ThrowIfNull(edges);

        var act = activities.ToDictionary(a => a.Name, StringComparer.Ordinal);
        var edgeArr = edges.ToArray();

        if (act.Count == 0)
        {
            return new CriticalPathReport(0, 0, Array.Empty<string>(),
                new Dictionary<string, double>(StringComparer.Ordinal),
                $"{Ns}: empty activity set; criticalDuration=0.");
        }

        // edge from→to means "from depends on to" → to runs before from.
        var preds = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var succs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var name in act.Keys)
        {
            preds[name] = new List<string>();
            succs[name] = new List<string>();
        }
        foreach (var e in edgeArr)
        {
            if (!act.ContainsKey(e.From) || !act.ContainsKey(e.To))
                throw new ArgumentException($"Edge references unknown activity: {e.From}->{e.To}");
            preds[e.From].Add(e.To);
            succs[e.To].Add(e.From);
        }

        // Kahn topo on prerequisite order: an activity is ready when all its
        // predecessors (preds[n]) have been emitted.
        var indeg = act.Keys.ToDictionary(n => n, n => preds[n].Count, StringComparer.Ordinal);
        var ready = new SortedSet<string>(
            indeg.Where(kv => kv.Value == 0).Select(kv => kv.Key),
            StringComparer.Ordinal);
        var topo = new List<string>(act.Count);
        while (ready.Count > 0)
        {
            var n = ready.Min!;
            ready.Remove(n);
            topo.Add(n);
            foreach (var s in succs[n])
                if (--indeg[s] == 0) ready.Add(s);
        }
        if (topo.Count != act.Count)
            throw new ArgumentException($"{Ns}: cycle detected; cannot compute critical path.");

        var ef = new Dictionary<string, double>(StringComparer.Ordinal);
        var parent = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var n in topo)
        {
            double bestPred = 0;
            string? bestParent = null;
            foreach (var p in preds[n].OrderBy(s => s, StringComparer.Ordinal))
            {
                double pf = ef[p];
                if (pf > bestPred || (pf == bestPred && bestParent is null))
                {
                    bestPred = pf;
                    bestParent = p;
                }
            }
            ef[n] = bestPred + act[n].Duration;
            parent[n] = bestParent;
        }

        // Pick sink (no successors) with max ef; tie-break by name asc.
        var sinks = act.Keys.Where(n => succs[n].Count == 0).ToArray();
        if (sinks.Length == 0) sinks = act.Keys.ToArray();
        string endNode = sinks
            .OrderByDescending(n => ef[n])
            .ThenBy(n => n, StringComparer.Ordinal)
            .First();

        var path = new List<string>();
        for (string? cur = endNode; cur is not null; cur = parent[cur])
            path.Add(cur);
        path.Reverse();

        string reason = $"{Ns}: CPM over {act.Count} activity/-ies, {edgeArr.Length} edge(s); criticalDuration={ef[endNode]:F3}, pathLen={path.Count}.";
        return new CriticalPathReport(act.Count, ef[endNode], path, ef, reason);
    }
}
