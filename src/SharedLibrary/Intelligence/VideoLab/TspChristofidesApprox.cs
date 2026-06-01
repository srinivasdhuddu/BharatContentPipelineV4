using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChristofidesReport(
    IReadOnlyList<int> Tour,
    double Cost,
    int VertexCount,
    string Reason);

/// <summary>
/// Christofides 3/2-approximation for metric TSP.
/// Steps:
///   (1) Build a minimum spanning tree T on the complete graph (Prim).
///   (2) Find odd-degree vertices in T; build a (deterministic, greedy) minimum-weight
///       perfect matching M on the induced subgraph.
///   (3) Form multigraph T ∪ M (every vertex has even degree).
///   (4) Walk an Eulerian circuit (Hierholzer); short-cut repeated vertices.
/// On metric instances (triangle inequality) cost(tour) &lt;= cost(T) + cost(M)
/// &lt;= OPT + OPT/2 = (3/2) * OPT.
/// Note: greedy matching is used (not optimum); the 3/2 bound assumes optimum matching;
/// here we ship the algorithm structure and feasibility guarantees.
/// </summary>
public static class TspChristofidesApprox
{
    private const string Ns = "VL.cog.tsp_christofides";

    public static ChristofidesReport Solve(double[,] dist)
    {
        if (dist is null) throw new ArgumentNullException(nameof(dist));
        int n = dist.GetLength(0);
        if (n != dist.GetLength(1)) throw new ArgumentException("distance matrix must be square.", nameof(dist));
        if (n < 2) throw new ArgumentException("need at least 2 cities.", nameof(dist));
        for (int i = 0; i < n; i++)
        {
            if (dist[i, i] != 0) throw new ArgumentException("dist[i,i] must be 0.", nameof(dist));
            for (int j = 0; j < n; j++)
            {
                if (dist[i, j] < 0) throw new ArgumentOutOfRangeException(nameof(dist), "dist must be non-negative.");
                if (Math.Abs(dist[i, j] - dist[j, i]) > 1e-12) throw new ArgumentException("dist must be symmetric.", nameof(dist));
            }
        }

        // (1) Prim's MST from vertex 0.
        var inTree = new bool[n];
        var bestEdge = new double[n];
        var parent = new int[n];
        for (int i = 0; i < n; i++) { bestEdge[i] = double.PositiveInfinity; parent[i] = -1; }
        bestEdge[0] = 0;
        var mstAdj = new List<int>[n];
        for (int i = 0; i < n; i++) mstAdj[i] = new();
        for (int it = 0; it < n; it++)
        {
            int v = -1;
            for (int i = 0; i < n; i++)
                if (!inTree[i] && (v == -1 || bestEdge[i] < bestEdge[v])) v = i;
            inTree[v] = true;
            if (parent[v] >= 0)
            {
                mstAdj[v].Add(parent[v]);
                mstAdj[parent[v]].Add(v);
            }
            for (int u = 0; u < n; u++)
                if (!inTree[u] && dist[v, u] < bestEdge[u]) { bestEdge[u] = dist[v, u]; parent[u] = v; }
        }

        // (2) Odd-degree vertices.
        var odds = new List<int>();
        for (int i = 0; i < n; i++) if (mstAdj[i].Count % 2 == 1) odds.Add(i);

        // Greedy minimum-weight perfect matching on odds (deterministic).
        var matched = new bool[n];
        var matching = new List<(int, int)>();
        var oddArr = odds.ToArray();
        Array.Sort(oddArr);
        for (int i = 0; i < oddArr.Length; i++)
        {
            int u = oddArr[i];
            if (matched[u]) continue;
            int bestV = -1; double bestW = double.PositiveInfinity;
            for (int j = i + 1; j < oddArr.Length; j++)
            {
                int v = oddArr[j];
                if (matched[v]) continue;
                if (dist[u, v] < bestW || (dist[u, v] == bestW && (bestV == -1 || v < bestV)))
                {
                    bestW = dist[u, v];
                    bestV = v;
                }
            }
            if (bestV >= 0)
            {
                matched[u] = true; matched[bestV] = true;
                matching.Add((u, bestV));
            }
        }

        // (3) Build multigraph as adjacency multiset.
        var multi = new List<int>[n];
        for (int i = 0; i < n; i++) multi[i] = new List<int>(mstAdj[i]);
        foreach (var (u, v) in matching)
        {
            multi[u].Add(v);
            multi[v].Add(u);
        }

        // (4) Hierholzer Eulerian circuit from vertex 0.
        var stack = new Stack<int>();
        var circuit = new List<int>();
        stack.Push(0);
        // Use index counters; remove edges by also removing the back-reference.
        while (stack.Count > 0)
        {
            int v = stack.Peek();
            if (multi[v].Count > 0)
            {
                int u = multi[v][multi[v].Count - 1];
                multi[v].RemoveAt(multi[v].Count - 1);
                // remove first matching back-edge
                int idx = multi[u].LastIndexOf(v);
                if (idx < 0) throw new InvalidOperationException("multigraph corruption");
                multi[u].RemoveAt(idx);
                stack.Push(u);
            }
            else
            {
                circuit.Add(stack.Pop());
            }
        }
        circuit.Reverse();

        // Short-cut repeats; build Hamiltonian tour ending at start.
        var visited = new bool[n];
        var tour = new List<int>();
        foreach (var v in circuit)
        {
            if (!visited[v]) { visited[v] = true; tour.Add(v); }
        }
        tour.Add(tour[0]);

        double cost = 0;
        for (int i = 0; i + 1 < tour.Count; i++) cost += dist[tour[i], tour[i + 1]];

        return new ChristofidesReport(
            tour,
            cost,
            n,
            $"{Ns}: MST + odd-degree matching + Euler shortcut; metric instances bound cost <= 1.5 * OPT (with optimum matching).");
    }
}
