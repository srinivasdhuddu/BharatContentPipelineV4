using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// 2-SAT solver via the implication-graph + SCC technique (Aspvall-Plass-Tarjan).
/// Each binary clause (a OR b) yields edges (NOT a -&gt; b) and (NOT b -&gt; a).
/// The 2-SAT instance is satisfiable iff no variable shares an SCC with its
/// negation. Computes Kosaraju SCCs in O(V+E). Pure projection.
/// </summary>
public static class ImplicationGraphProjector
{
    private const string Ns = "VL.cog.implgraph";

    public static ImplicationReport Solve(int variableCount, IReadOnlyList<IReadOnlyList<int>> clauses)
    {
        if (variableCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(variableCount), "variableCount must be > 0.");
        ArgumentNullException.ThrowIfNull(clauses);

        var n = variableCount;
        // Encode literal: variable v in [1..n], positive -> 2*(v-1), negative -> 2*(v-1)+1.
        var nodes = 2 * n;
        var graph = new List<List<int>>(nodes);
        var rgraph = new List<List<int>>(nodes);
        for (var i = 0; i < nodes; i++) { graph.Add(new List<int>()); rgraph.Add(new List<int>()); }

        int Idx(int lit)
        {
            if (lit == 0 || Math.Abs(lit) > n)
                throw new ArgumentException($"Literal {lit} out of range.", nameof(clauses));
            var v = Math.Abs(lit) - 1;
            return lit > 0 ? 2 * v : 2 * v + 1;
        }
        int Neg(int idx) => idx ^ 1;

        foreach (var c in clauses)
        {
            if (c is null || c.Count == 0 || c.Count > 2)
                throw new ArgumentException("Each clause must have 1 or 2 literals.", nameof(clauses));
            if (c.Count == 1)
            {
                // (a) -> (NOT a -> a). Implies a is true.
                var a = Idx(c[0]);
                graph[Neg(a)].Add(a);
                rgraph[a].Add(Neg(a));
            }
            else
            {
                var a = Idx(c[0]);
                var b = Idx(c[1]);
                graph[Neg(a)].Add(b); rgraph[b].Add(Neg(a));
                graph[Neg(b)].Add(a); rgraph[a].Add(Neg(b));
            }
        }

        // Kosaraju pass 1: order by finish time on graph.
        var visited = new bool[nodes];
        var order = new List<int>(nodes);
        for (var s = 0; s < nodes; s++)
        {
            if (visited[s]) continue;
            var stack = new Stack<(int Node, int Iter)>();
            stack.Push((s, 0));
            visited[s] = true;
            while (stack.Count > 0)
            {
                var (node, iter) = stack.Pop();
                if (iter < graph[node].Count)
                {
                    stack.Push((node, iter + 1));
                    var next = graph[node][iter];
                    if (!visited[next]) { visited[next] = true; stack.Push((next, 0)); }
                }
                else { order.Add(node); }
            }
        }

        // Pass 2: assign components on reversed graph in reverse finish order.
        var comp = new int[nodes];
        for (var i = 0; i < nodes; i++) comp[i] = -1;
        var compId = 0;
        for (var i = order.Count - 1; i >= 0; i--)
        {
            var s = order[i];
            if (comp[s] != -1) continue;
            var stack = new Stack<int>();
            stack.Push(s); comp[s] = compId;
            while (stack.Count > 0)
            {
                var u = stack.Pop();
                foreach (var v in rgraph[u])
                    if (comp[v] == -1) { comp[v] = compId; stack.Push(v); }
            }
            compId++;
        }

        // Satisfiability: var v is unsat iff comp[2v] == comp[2v+1].
        var satisfiable = true;
        var assignment = new Dictionary<int, bool>();
        for (var v = 0; v < n; v++)
        {
            if (comp[2 * v] == comp[2 * v + 1]) { satisfiable = false; break; }
            // Lower component (later in topo order on graph) is true.
            assignment[v + 1] = comp[2 * v] > comp[2 * v + 1];
        }

        var reason = $"{Ns}: vars={n} clauses={clauses.Count} sccs={compId} sat={satisfiable}";
        return new ImplicationReport(satisfiable, satisfiable ? assignment : null, compId, reason);
    }
}

public sealed record ImplicationReport(
    bool Satisfiable,
    IReadOnlyDictionary<int, bool>? Assignment,
    int SccCount,
    string Reason);
