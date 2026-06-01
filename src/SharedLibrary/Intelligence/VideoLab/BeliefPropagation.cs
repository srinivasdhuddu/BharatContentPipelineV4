using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record BeliefPropagationReport(
    IReadOnlyList<double[]> Marginals,
    int NodeCount,
    int DomainSize,
    string Reason);

/// <summary>
/// Sum-product belief propagation on a pairwise tree-structured graphical model.
/// Computes exact marginals p(x_i) by passing messages
///   m_{i->j}(x_j) = sum_{x_i} phi_i(x_i) psi_{ij}(x_i,x_j) prod_{k in N(i)\{j}} m_{k->i}(x_i)
/// then b_i(x_i) ∝ phi_i(x_i) prod_{k in N(i)} m_{k->i}(x_i).
/// Two-pass schedule (leaves -> root, root -> leaves). Tree must be connected and acyclic.
/// </summary>
public static class BeliefPropagation
{
    private const string Ns = "VL.cog.bp";

    public sealed record Edge(int I, int J, double[,] Psi);

    public static BeliefPropagationReport Run(
        int nodeCount,
        int domainSize,
        IReadOnlyList<double[]> unary,
        IReadOnlyList<Edge> edges)
    {
        if (nodeCount <= 0) throw new ArgumentOutOfRangeException(nameof(nodeCount));
        if (domainSize <= 0) throw new ArgumentOutOfRangeException(nameof(domainSize));
        if (unary is null) throw new ArgumentNullException(nameof(unary));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (unary.Count != nodeCount) throw new ArgumentException("unary count != nodeCount", nameof(unary));
        foreach (var phi in unary)
            if (phi is null || phi.Length != domainSize) throw new ArgumentException("unary[i] length != domainSize", nameof(unary));

        // Build adjacency and validate tree (connected, |E| = N-1, no self-loops, no duplicates).
        if (edges.Count != nodeCount - 1) throw new ArgumentException("edges.Count must equal nodeCount-1 for a tree.", nameof(edges));
        var adj = new List<(int Nbr, int EdgeIdx, bool Forward)>[nodeCount];
        for (int i = 0; i < nodeCount; i++) adj[i] = new();
        var seen = new HashSet<(int, int)>();
        for (int e = 0; e < edges.Count; e++)
        {
            var ed = edges[e];
            if (ed is null) throw new ArgumentException("null edge", nameof(edges));
            if (ed.I < 0 || ed.I >= nodeCount || ed.J < 0 || ed.J >= nodeCount) throw new ArgumentOutOfRangeException(nameof(edges));
            if (ed.I == ed.J) throw new ArgumentException("self-loop", nameof(edges));
            if (ed.Psi.GetLength(0) != domainSize || ed.Psi.GetLength(1) != domainSize) throw new ArgumentException("psi shape mismatch", nameof(edges));
            var key = ed.I < ed.J ? (ed.I, ed.J) : (ed.J, ed.I);
            if (!seen.Add(key)) throw new ArgumentException("duplicate edge", nameof(edges));
            adj[ed.I].Add((ed.J, e, true));
            adj[ed.J].Add((ed.I, e, false));
        }

        // Connectivity check.
        var visited = new bool[nodeCount];
        var stack = new Stack<int>();
        stack.Push(0);
        visited[0] = true;
        int seenCount = 1;
        while (stack.Count > 0)
        {
            int u = stack.Pop();
            foreach (var (nbr, _, _) in adj[u])
                if (!visited[nbr]) { visited[nbr] = true; seenCount++; stack.Push(nbr); }
        }
        if (seenCount != nodeCount) throw new ArgumentException("graph is not connected; not a tree.", nameof(edges));

        // BFS order from root 0 to obtain parent[] for two-pass schedule.
        var parent = new int[nodeCount];
        var parentEdge = new int[nodeCount];
        var order = new int[nodeCount];
        for (int i = 0; i < nodeCount; i++) parent[i] = -1;
        var queue = new Queue<int>();
        queue.Enqueue(0);
        Array.Clear(visited);
        visited[0] = true;
        int idx = 0;
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            order[idx++] = u;
            foreach (var (nbr, eidx, _) in adj[u])
                if (!visited[nbr]) { visited[nbr] = true; parent[nbr] = u; parentEdge[nbr] = eidx; queue.Enqueue(nbr); }
        }

        // Messages keyed by (from, to). Use dictionary on (i,j).
        var msg = new Dictionary<(int, int), double[]>();

        // Helper: psi-matrix oriented as psi[x_i, x_j] for the canonical (I,J) of the edge.
        double[,] PsiOf(int eIdx) => edges[eIdx].Psi;
        bool ForwardFrom(int eIdx, int from) => edges[eIdx].I == from;

        // Upward pass: process in reverse BFS order so children come before parents.
        for (int p = nodeCount - 1; p >= 1; p--)
        {
            int u = order[p];
            int par = parent[u];
            int eIdx = parentEdge[u];
            // Compute m_{u->par}(x_par) = sum_{x_u} phi_u(x_u) psi(x_u, x_par) prod_{k child of u} m_{k->u}(x_u)
            var mu = new double[domainSize];
            var nodeBelief = (double[])unary[u].Clone();
            foreach (var (nbr, _, _) in adj[u])
            {
                if (nbr == par) continue;
                var inMsg = msg[(nbr, u)];
                for (int x = 0; x < domainSize; x++) nodeBelief[x] *= inMsg[x];
            }
            var psi = PsiOf(eIdx);
            bool fwd = ForwardFrom(eIdx, u); // u is row if fwd
            for (int xj = 0; xj < domainSize; xj++)
            {
                double s = 0;
                for (int xu = 0; xu < domainSize; xu++)
                {
                    double pij = fwd ? psi[xu, xj] : psi[xj, xu];
                    s += nodeBelief[xu] * pij;
                }
                mu[xj] = s;
            }
            Normalize(mu);
            msg[(u, par)] = mu;
        }

        // Downward pass.
        for (int p = 0; p < nodeCount; p++)
        {
            int u = order[p];
            // For each child c of u, compute m_{u->c}.
            foreach (var (c, eIdx, _) in adj[u])
            {
                if (parent[c] != u) continue; // only true children in BFS tree
                var nodeBelief = (double[])unary[u].Clone();
                foreach (var (nbr, _, _) in adj[u])
                {
                    if (nbr == c) continue;
                    var inMsg = msg[(nbr, u)];
                    for (int x = 0; x < domainSize; x++) nodeBelief[x] *= inMsg[x];
                }
                var psi = PsiOf(eIdx);
                bool fwd = ForwardFrom(eIdx, u);
                var mu = new double[domainSize];
                for (int xc = 0; xc < domainSize; xc++)
                {
                    double s = 0;
                    for (int xu = 0; xu < domainSize; xu++)
                    {
                        double pij = fwd ? psi[xu, xc] : psi[xc, xu];
                        s += nodeBelief[xu] * pij;
                    }
                    mu[xc] = s;
                }
                Normalize(mu);
                msg[(u, c)] = mu;
            }
        }

        // Compute marginals.
        var marginals = new double[nodeCount][];
        for (int u = 0; u < nodeCount; u++)
        {
            var b = (double[])unary[u].Clone();
            foreach (var (nbr, _, _) in adj[u])
            {
                var inMsg = msg[(nbr, u)];
                for (int x = 0; x < domainSize; x++) b[x] *= inMsg[x];
            }
            Normalize(b);
            marginals[u] = b;
        }

        return new BeliefPropagationReport(
            marginals,
            nodeCount,
            domainSize,
            $"{Ns}: sum-product on tree (N={nodeCount}, K={domainSize}, |E|={edges.Count}); two-pass schedule yields exact marginals.");
    }

    private static void Normalize(double[] v)
    {
        double s = 0;
        for (int i = 0; i < v.Length; i++) s += v[i];
        if (s <= 0) throw new InvalidOperationException("non-positive message mass; check potentials.");
        for (int i = 0; i < v.Length; i++) v[i] /= s;
    }
}
