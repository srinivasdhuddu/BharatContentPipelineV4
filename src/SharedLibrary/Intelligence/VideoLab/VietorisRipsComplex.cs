using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record VietorisRipsResult(
    int[][] Edges,
    int[][] Triangles,
    int VertexCount,
    string Reason);

/// <summary>
/// Vietoris-Rips complex VR(X, eps) on a finite point cloud X with the
/// Euclidean metric. Includes a 1-simplex (edge) (i,j) iff d(x_i,x_j) &lt;= eps,
/// and a 2-simplex (i,j,k) iff all pairwise distances are &lt;= eps. Used as
/// the standard combinatorial scaffold for persistent homology of metric
/// data; full skeleton up to dimension 2 here.
/// </summary>
public static class VietorisRipsComplex
{
    private const string Ns = "VL.cog.vrips";

    public static VietorisRipsResult Build(double[,] points, double epsilon)
    {
        if (points is null) throw new ArgumentNullException(nameof(points));
        int n = points.GetLength(0), d = points.GetLength(1);
        if (n == 0) throw new ArgumentException("points must be non-empty.", nameof(points));
        if (!(epsilon >= 0)) throw new ArgumentOutOfRangeException(nameof(epsilon));

        var edges = new List<int[]>();
        var dist = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                double s = 0;
                for (int k = 0; k < d; k++) { double diff = points[i, k] - points[j, k]; s += diff * diff; }
                double dij = Math.Sqrt(s);
                dist[i, j] = dij; dist[j, i] = dij;
                if (dij <= epsilon) edges.Add(new[] { i, j });
            }

        var triangles = new List<int[]>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (dist[i, j] > epsilon) continue;
                for (int k = j + 1; k < n; k++)
                    if (dist[i, k] <= epsilon && dist[j, k] <= epsilon)
                        triangles.Add(new[] { i, j, k });
            }

        return new VietorisRipsResult(
            edges.ToArray(), triangles.ToArray(), n,
            $"{Ns} n={n}, dim={d}, eps={epsilon:G6}, |E|={edges.Count}, |T|={triangles.Count}");
    }
}
