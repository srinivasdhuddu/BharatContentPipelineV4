using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record WaitForEdge(string Waiter, string Holder)
{
    public string Waiter { get; } = string.IsNullOrWhiteSpace(Waiter)
        ? throw new ArgumentException("Waiter required.", nameof(Waiter)) : Waiter;
    public string Holder { get; } = string.IsNullOrWhiteSpace(Holder)
        ? throw new ArgumentException("Holder required.", nameof(Holder)) : Holder;
}

public sealed record DeadlockReport(
    int ThreadCount,
    int EdgeCount,
    bool DeadlockDetected,
    IReadOnlyList<string> CycleThreads,
    string Reason);

public static class DeadlockDetector
{
    private const string Ns = "VL.cog.deadlock";

    /// <summary>
    /// Detect a deadlock as a cycle in the wait-for graph: thread A → B means A is blocked
    /// waiting on a resource held by B. A cycle ⇒ no thread can ever progress ⇒ deadlock.
    /// Iterative DFS with three-colour marking; first detected cycle is reported.
    /// </summary>
    public static DeadlockReport Detect(
        IReadOnlyList<string> threads,
        IReadOnlyList<WaitForEdge> edges)
    {
        if (threads is null) throw new ArgumentNullException(nameof(threads));
        if (edges is null) throw new ArgumentNullException(nameof(edges));

        var nodeSet = new HashSet<string>(StringComparer.Ordinal);
        var nodeList = new List<string>();
        foreach (var t in threads)
        {
            if (string.IsNullOrWhiteSpace(t))
                throw new ArgumentException("Thread id required.", nameof(threads));
            if (nodeSet.Add(t)) nodeList.Add(t);
        }

        var adj = nodeList.ToDictionary(n => n, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var e in edges)
        {
            if (!adj.ContainsKey(e.Waiter))
                throw new ArgumentException($"Edge.Waiter '{e.Waiter}' not in threads.", nameof(edges));
            if (!adj.ContainsKey(e.Holder))
                throw new ArgumentException($"Edge.Holder '{e.Holder}' not in threads.", nameof(edges));
            adj[e.Waiter].Add(e.Holder);
        }

        // colour: 0 = unvisited, 1 = on-stack, 2 = done
        var colour = nodeList.ToDictionary(n => n, _ => 0, StringComparer.Ordinal);
        var parent = new Dictionary<string, string?>(StringComparer.Ordinal);
        var cycle = new List<string>();

        bool Dfs(string start)
        {
            var stack = new Stack<(string node, int nextChildIdx)>();
            stack.Push((start, 0));
            colour[start] = 1;
            parent[start] = null;
            while (stack.Count > 0)
            {
                var (u, i) = stack.Pop();
                var children = adj[u];
                if (i < children.Count)
                {
                    stack.Push((u, i + 1));
                    var v = children[i];
                    if (colour[v] == 1)
                    {
                        // Back-edge u → v: cycle is v ... u, then back to v.
                        cycle.Add(v);
                        var cur = u;
                        while (cur != v && cur is not null)
                        {
                            cycle.Add(cur);
                            cur = parent[cur];
                        }
                        cycle.Reverse();
                        return true;
                    }
                    if (colour[v] == 0)
                    {
                        colour[v] = 1;
                        parent[v] = u;
                        stack.Push((v, 0));
                    }
                }
                else
                {
                    colour[u] = 2;
                }
            }
            return false;
        }

        foreach (var n in nodeList)
        {
            if (colour[n] == 0 && Dfs(n)) break;
        }

        var deadlocked = cycle.Count > 0;
        return new DeadlockReport(
            nodeList.Count,
            edges.Count,
            deadlocked,
            cycle,
            deadlocked
                ? $"{Ns}: deadlock cycle of {cycle.Count} thread(s) detected"
                : $"{Ns}: no deadlock");
    }
}
