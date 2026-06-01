using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record VertexCoverReport(
    IReadOnlyList<int> Cover,
    IReadOnlyList<(int U, int V)> Matching,
    int VertexCount,
    int EdgeCount,
    string Reason);

/// <summary>
/// 2-approximation for unweighted Vertex Cover via maximal matching.
/// Repeatedly pick any uncovered edge (u,v), add BOTH endpoints to the cover, then
/// remove all edges incident to u or v. Output cover size |C| satisfies |C| = 2|M|
/// where M is the maximal matching produced; since OPT >= |M| (any cover must hit
/// every matched edge with at least one endpoint), |C| <= 2 * OPT.
/// </summary>
public static class VertexCoverApprox2
{
    private const string Ns = "VL.cog.vcover2";

    public static VertexCoverReport Build(int vertexCount, IReadOnlyList<(int U, int V)> edges)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        foreach (var (u, v) in edges)
        {
            if (u < 0 || u >= vertexCount || v < 0 || v >= vertexCount) throw new ArgumentOutOfRangeException(nameof(edges));
        }

        var cover = new SortedSet<int>();
        var matching = new List<(int, int)>();
        var inCover = new bool[vertexCount];

        foreach (var (u, v) in edges)
        {
            if (u == v) continue; // self-loop covered trivially; skip
            if (inCover[u] || inCover[v]) continue;
            inCover[u] = true;
            inCover[v] = true;
            cover.Add(u);
            cover.Add(v);
            int a = Math.Min(u, v), b = Math.Max(u, v);
            matching.Add((a, b));
        }

        int coverSize = cover.Count;
        return new VertexCoverReport(
            new List<int>(cover),
            matching,
            vertexCount,
            edges.Count,
            $"{Ns}: maximal matching |M|={matching.Count}, cover |C|={coverSize} <= 2*OPT (Gavril/Yannakakis bound).");
    }
}
