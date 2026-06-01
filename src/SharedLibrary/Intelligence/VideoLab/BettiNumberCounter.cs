using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BettiNumbersResult(
    int Beta0,
    int Beta1,
    int EulerCharacteristic,
    string Reason);

/// <summary>
/// Combinatorial Betti numbers of a 2-skeleton simplicial complex with V
/// vertices, E undirected edges, and T 2-simplices (triangles). beta_0 =
/// number of connected components (union-find on edge graph). beta_1 from
/// Euler characteristic chi = V - E + T = beta_0 - beta_1 + beta_2. Under
/// the assumption that the complex has no enclosed 3-voids (beta_2 = 0,
/// typical for filtered point-cloud complexes in the plane) we recover
/// beta_1 = beta_0 - chi.
/// </summary>
public static class BettiNumberCounter
{
    private const string Ns = "VL.cog.betti";

    public static BettiNumbersResult Compute(int vertexCount, int[][] edges, int[][] triangles)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (triangles is null) throw new ArgumentNullException(nameof(triangles));

        var parent = new int[vertexCount];
        var rank = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        void Union(int a, int b)
        {
            int ra = Find(a), rb = Find(b);
            if (ra == rb) return;
            if (rank[ra] < rank[rb]) parent[ra] = rb;
            else if (rank[ra] > rank[rb]) parent[rb] = ra;
            else { parent[rb] = ra; rank[ra]++; }
        }

        for (int i = 0; i < edges.Length; i++)
        {
            var e = edges[i];
            if (e is null || e.Length != 2) throw new ArgumentException($"edge {i} malformed.", nameof(edges));
            if (e[0] < 0 || e[0] >= vertexCount || e[1] < 0 || e[1] >= vertexCount)
                throw new ArgumentOutOfRangeException(nameof(edges), $"edge {i} index out of range.");
            Union(e[0], e[1]);
        }

        var roots = new HashSet<int>();
        for (int i = 0; i < vertexCount; i++) roots.Add(Find(i));
        int beta0 = roots.Count;

        int chi = vertexCount - edges.Length + triangles.Length;
        int beta1 = beta0 - chi;

        return new BettiNumbersResult(
            beta0, beta1, chi,
            $"{Ns} V={vertexCount}, E={edges.Length}, T={triangles.Length}, chi={chi}, beta0={beta0}, beta1={beta1}");
    }
}
