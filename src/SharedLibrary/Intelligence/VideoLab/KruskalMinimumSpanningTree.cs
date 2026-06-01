using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KruskalEdge(int U, int V, double Weight)
{
    public int U { get; } = U >= 0 ? U : throw new ArgumentOutOfRangeException(nameof(U));
    public int V { get; } = V >= 0 ? V : throw new ArgumentOutOfRangeException(nameof(V));
    public double Weight { get; } = double.IsNaN(Weight)
        ? throw new ArgumentOutOfRangeException(nameof(Weight), "weight must be a number") : Weight;
}

public sealed record KruskalMstReport(
    IReadOnlyList<KruskalEdge> MstEdges,
    double TotalWeight,
    int Components,
    int VertexCount,
    bool IsSpanning,
    string Reason);

public static class KruskalMinimumSpanningTree
{
    private const string Ns = "VL.cog.kruskal";

    /// <summary>Computes a minimum spanning forest by sorting edges ascending by weight
    /// and greedily accepting edges that connect distinct components (union-find with
    /// path compression and union-by-rank). For a connected graph yields a tree of
    /// exactly V-1 edges.</summary>
    public static KruskalMstReport Run(int vertexCount, IReadOnlyList<KruskalEdge> edges)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        for (int e = 0; e < edges.Count; e++)
        {
            if (edges[e].U >= vertexCount || edges[e].V >= vertexCount)
                throw new ArgumentOutOfRangeException(nameof(edges), $"edge {e} out of range");
        }

        // Stable order: by weight, then by (U,V) for deterministic output.
        var indexed = new (KruskalEdge E, int Idx)[edges.Count];
        for (int i = 0; i < edges.Count; i++) indexed[i] = (edges[i], i);
        Array.Sort(indexed, (a, b) =>
        {
            int c = a.E.Weight.CompareTo(b.E.Weight);
            if (c != 0) return c;
            c = a.E.U.CompareTo(b.E.U);
            if (c != 0) return c;
            c = a.E.V.CompareTo(b.E.V);
            if (c != 0) return c;
            return a.Idx.CompareTo(b.Idx);
        });

        var parent = new int[vertexCount];
        var rank = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++) parent[i] = i;

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        bool Union(int a, int b)
        {
            int ra = Find(a), rb = Find(b);
            if (ra == rb) return false;
            if (rank[ra] < rank[rb]) (ra, rb) = (rb, ra);
            parent[rb] = ra;
            if (rank[ra] == rank[rb]) rank[ra]++;
            return true;
        }

        var mst = new List<KruskalEdge>(Math.Max(0, vertexCount - 1));
        double total = 0.0;
        for (int i = 0; i < indexed.Length; i++)
        {
            var ed = indexed[i].E;
            if (ed.U == ed.V) continue; // self-loop: never in MST
            if (Union(ed.U, ed.V))
            {
                mst.Add(ed);
                total += ed.Weight;
                if (mst.Count == vertexCount - 1) break;
            }
        }

        // Component count.
        var roots = new HashSet<int>();
        for (int i = 0; i < vertexCount; i++) roots.Add(Find(i));
        int components = roots.Count;
        bool isSpanning = components == 1;

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} V={1}, E={2}, |MST|={3}, w={4:0.######}, components={5}, spanning={6}",
            Ns, vertexCount, edges.Count, mst.Count, total, components, isSpanning);
        return new KruskalMstReport(mst, total, components, vertexCount, isSpanning, reason);
    }
}
