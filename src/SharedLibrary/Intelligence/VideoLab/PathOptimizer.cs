using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record WeightedGraphEdge
{
    public string From { get; }
    public string To { get; }
    public double Weight { get; }

    public WeightedGraphEdge(string from, string to, double weight)
    {
        if (string.IsNullOrWhiteSpace(from))
            throw new ArgumentException("From is required.", nameof(from));
        if (string.IsNullOrWhiteSpace(to))
            throw new ArgumentException("To is required.", nameof(to));
        if (double.IsNaN(weight) || double.IsInfinity(weight) || weight < 0)
            throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be finite and non-negative.");
        From = from;
        To = to;
        Weight = weight;
    }
}

public sealed record PathOptimizationReport(
    int NodeCount,
    int EdgeCount,
    string Source,
    string Target,
    bool Reachable,
    double TotalCost,
    int Hops,
    IReadOnlyList<string> Path,
    string Reason);

public static class PathOptimizer
{
    private const string Ns = "VL.cog.path";

    public static PathOptimizationReport Optimize(IEnumerable<WeightedGraphEdge> edges, string source, string target)
    {
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source is required.", nameof(source));
        if (string.IsNullOrWhiteSpace(target))
            throw new ArgumentException("Target is required.", nameof(target));

        var list = edges.ToList();
        var adj = new Dictionary<string, List<(string to, double w)>>(StringComparer.Ordinal);
        var nodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in list)
        {
            nodes.Add(e.From);
            nodes.Add(e.To);
            if (!adj.TryGetValue(e.From, out var l))
            {
                l = new List<(string, double)>();
                adj[e.From] = l;
            }
            l.Add((e.To, e.Weight));
        }
        nodes.Add(source);
        nodes.Add(target);

        var dist = new Dictionary<string, double>(StringComparer.Ordinal);
        var prev = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var n in nodes) { dist[n] = double.PositiveInfinity; prev[n] = null; }
        dist[source] = 0;

        // Simple O(V^2) Dijkstra (no priority queue dependency)
        var unvisited = new HashSet<string>(nodes, StringComparer.Ordinal);
        while (unvisited.Count > 0)
        {
            string? u = null;
            double best = double.PositiveInfinity;
            foreach (var n in unvisited)
            {
                if (dist[n] < best) { best = dist[n]; u = n; }
            }
            if (u is null || double.IsPositiveInfinity(best)) break;
            unvisited.Remove(u);
            if (u == target) break;
            if (!adj.TryGetValue(u, out var neighbours)) continue;
            foreach (var (v, w) in neighbours)
            {
                double alt = dist[u] + w;
                if (alt < dist[v])
                {
                    dist[v] = alt;
                    prev[v] = u;
                }
            }
        }

        bool reachable = !double.IsPositiveInfinity(dist[target]);
        var path = new List<string>();
        if (reachable)
        {
            string? cur = target;
            while (cur is not null)
            {
                path.Add(cur);
                cur = prev[cur];
            }
            path.Reverse();
        }

        double totalCost = reachable ? dist[target] : double.PositiveInfinity;
        int hops = reachable ? Math.Max(0, path.Count - 1) : 0;

        string reason = string.Format(
            CultureInfo.InvariantCulture,
            "{0} nodes={1} edges={2} src={3} tgt={4} reach={5} cost={6} hops={7}",
            Ns, nodes.Count, list.Count, source, target, reachable,
            reachable ? totalCost.ToString("F4", CultureInfo.InvariantCulture) : "inf",
            hops);

        return new PathOptimizationReport(
            nodes.Count, list.Count, source, target, reachable, totalCost, hops, path, reason);
    }
}
