using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BellmanFordEdge(int From, int To, double Weight)
{
    public int From { get; } = From >= 0 ? From : throw new ArgumentOutOfRangeException(nameof(From));
    public int To { get; } = To >= 0 ? To : throw new ArgumentOutOfRangeException(nameof(To));
    public double Weight { get; } = double.IsNaN(Weight)
        ? throw new ArgumentOutOfRangeException(nameof(Weight), "weight must be a number")
        : Weight;
}

public sealed record BellmanFordReport(
    IReadOnlyList<double> Distances,
    IReadOnlyList<int> Predecessors,
    int Source,
    int VertexCount,
    bool HasNegativeCycle,
    int Iterations,
    string Reason);

public static class BellmanFordShortestPath
{
    private const string Ns = "VL.cog.bf";
    private const int NoPred = -1;

    /// <summary>Single-source shortest paths permitting negative edge weights.
    /// Performs (V-1) full edge relaxations; one extra pass detects negative-weight cycles.
    /// Distances of vertices reachable from a negative cycle become NegativeInfinity.</summary>
    public static BellmanFordReport Run(int vertexCount, IReadOnlyList<BellmanFordEdge> edges, int source)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (source < 0 || source >= vertexCount) throw new ArgumentOutOfRangeException(nameof(source));
        for (int e = 0; e < edges.Count; e++)
        {
            if (edges[e].From >= vertexCount || edges[e].To >= vertexCount)
                throw new ArgumentOutOfRangeException(nameof(edges), $"edge {e} out of range");
        }

        var dist = new double[vertexCount];
        var pred = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++) { dist[i] = double.PositiveInfinity; pred[i] = NoPred; }
        dist[source] = 0.0;

        int iterations = 0;
        // V-1 passes; early-stop if no relaxation occurred.
        for (int pass = 0; pass < vertexCount - 1; pass++)
        {
            iterations++;
            bool changed = false;
            for (int e = 0; e < edges.Count; e++)
            {
                var ed = edges[e];
                if (double.IsPositiveInfinity(dist[ed.From])) continue;
                double nd = dist[ed.From] + ed.Weight;
                if (nd < dist[ed.To])
                {
                    dist[ed.To] = nd;
                    pred[ed.To] = ed.From;
                    changed = true;
                }
            }
            if (!changed) break;
        }

        // Negative-cycle detection: any further relaxation indicates a cycle.
        bool hasNegCycle = false;
        for (int e = 0; e < edges.Count; e++)
        {
            var ed = edges[e];
            if (double.IsPositiveInfinity(dist[ed.From])) continue;
            if (dist[ed.From] + ed.Weight < dist[ed.To])
            {
                hasNegCycle = true;
                break;
            }
        }
        if (hasNegCycle)
        {
            // Propagate -inf to all vertices reachable from any relaxable edge through V more passes.
            for (int pass = 0; pass < vertexCount; pass++)
            {
                for (int e = 0; e < edges.Count; e++)
                {
                    var ed = edges[e];
                    if (double.IsPositiveInfinity(dist[ed.From])) continue;
                    if (double.IsNegativeInfinity(dist[ed.From]) ||
                        dist[ed.From] + ed.Weight < dist[ed.To])
                    {
                        dist[ed.To] = double.NegativeInfinity;
                        pred[ed.To] = NoPred;
                    }
                }
            }
        }

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} V={1}, E={2}, src={3}, iters={4}, negCycle={5}",
            Ns, vertexCount, edges.Count, source, iterations, hasNegCycle);
        return new BellmanFordReport(dist, pred, source, vertexCount, hasNegCycle, iterations, reason);
    }
}
