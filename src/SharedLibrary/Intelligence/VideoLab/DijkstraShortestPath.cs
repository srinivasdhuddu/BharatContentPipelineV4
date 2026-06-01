using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DijkstraEdge(int From, int To, double Weight)
{
    public int From { get; } = From >= 0 ? From : throw new ArgumentOutOfRangeException(nameof(From));
    public int To { get; } = To >= 0 ? To : throw new ArgumentOutOfRangeException(nameof(To));
    public double Weight { get; } = (double.IsNaN(Weight) || Weight < 0.0)
        ? throw new ArgumentOutOfRangeException(nameof(Weight), "Dijkstra requires non-negative weights")
        : Weight;
}

public sealed record DijkstraShortestPathReport(
    IReadOnlyList<double> Distances,
    IReadOnlyList<int> Predecessors,
    int Source,
    int VertexCount,
    int EdgesRelaxed,
    string Reason);

public static class DijkstraShortestPath
{
    private const string Ns = "VL.cog.dijkstra";
    private const int NoPred = -1;

    /// <summary>Single-source shortest paths on a graph with non-negative edge weights
    /// using a binary-min-heap priority queue. Distances[v] = +inf for unreachable v.</summary>
    public static DijkstraShortestPathReport Run(int vertexCount, IReadOnlyList<DijkstraEdge> edges, int source)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (source < 0 || source >= vertexCount) throw new ArgumentOutOfRangeException(nameof(source));

        // Adjacency list of (to, weight).
        var adj = new List<(int To, double W)>[vertexCount];
        for (int i = 0; i < vertexCount; i++) adj[i] = new List<(int, double)>();
        for (int e = 0; e < edges.Count; e++)
        {
            var ed = edges[e];
            if (ed.From >= vertexCount || ed.To >= vertexCount)
                throw new ArgumentOutOfRangeException(nameof(edges), $"edge {e} out of range");
            adj[ed.From].Add((ed.To, ed.Weight));
        }

        var dist = new double[vertexCount];
        var pred = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++) { dist[i] = double.PositiveInfinity; pred[i] = NoPred; }
        dist[source] = 0.0;

        var pq = new MinHeap();
        pq.Push(source, 0.0);
        int relaxed = 0;

        while (pq.TryPop(out int u, out double du))
        {
            if (du > dist[u]) continue; // stale entry
            var nbrs = adj[u];
            for (int k = 0; k < nbrs.Count; k++)
            {
                var (v, w) = nbrs[k];
                double nd = du + w;
                relaxed++;
                if (nd < dist[v])
                {
                    dist[v] = nd;
                    pred[v] = u;
                    pq.Push(v, nd);
                }
            }
        }

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} V={1}, E={2}, src={3}, relaxed={4}", Ns, vertexCount, edges.Count, source, relaxed);
        return new DijkstraShortestPathReport(dist, pred, source, vertexCount, relaxed, reason);
    }

    private sealed class MinHeap
    {
        private readonly List<(int Node, double Key)> _h = new();
        public int Count => _h.Count;

        public void Push(int node, double key)
        {
            _h.Add((node, key));
            SiftUp(_h.Count - 1);
        }

        public bool TryPop(out int node, out double key)
        {
            if (_h.Count == 0) { node = -1; key = 0.0; return false; }
            (node, key) = _h[0];
            int last = _h.Count - 1;
            if (last == 0) { _h.RemoveAt(0); return true; }
            _h[0] = _h[last];
            _h.RemoveAt(last);
            SiftDown(0);
            return true;
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_h[i].Key < _h[p].Key) { (_h[i], _h[p]) = (_h[p], _h[i]); i = p; } else break;
            }
        }

        private void SiftDown(int i)
        {
            int n = _h.Count;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, s = i;
                if (l < n && _h[l].Key < _h[s].Key) s = l;
                if (r < n && _h[r].Key < _h[s].Key) s = r;
                if (s == i) break;
                (_h[i], _h[s]) = (_h[s], _h[i]);
                i = s;
            }
        }
    }
}
