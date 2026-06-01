using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record KCenterResult(
    IReadOnlyList<int> Centers,
    IReadOnlyList<int> Assignment,
    double Radius,
    string Reason);

/// <summary>
/// Gonzalez 2-approximation for metric k-center. Repeatedly picks the point
/// farthest from the current center set. Achieves R &lt;= 2 * R* under the
/// triangle inequality (proof: by pigeonhole, two of the k+1 farthest-picked
/// points share an OPT center, so their distance is &lt;= 2R*; this distance
/// equals our final radius).
/// </summary>
public static class KCenterGreedy2Approx
{
    private const string Ns = "VL.cog.kcenter";

    public static KCenterResult Solve(double[,] dist, int k)
    {
        if (dist is null) throw new ArgumentNullException(nameof(dist));
        int n = dist.GetLength(0);
        if (dist.GetLength(1) != n) throw new ArgumentException("dist must be square.", nameof(dist));
        if (n == 0) throw new ArgumentException("dist must be non-empty.", nameof(dist));
        if (k <= 0 || k > n) throw new ArgumentOutOfRangeException(nameof(k), "k must be in [1,n].");

        var centers = new List<int>(k);
        var minDist = new double[n];
        for (int i = 0; i < n; i++) minDist[i] = double.PositiveInfinity;

        // Seed with vertex 0 (deterministic).
        centers.Add(0);
        for (int i = 0; i < n; i++) minDist[i] = dist[i, 0];

        for (int c = 1; c < k; c++)
        {
            int far = 0; double best = -1;
            for (int i = 0; i < n; i++) if (minDist[i] > best) { best = minDist[i]; far = i; }
            centers.Add(far);
            for (int i = 0; i < n; i++) if (dist[i, far] < minDist[i]) minDist[i] = dist[i, far];
        }

        var assignment = new int[n];
        double radius = 0;
        for (int i = 0; i < n; i++)
        {
            int bestC = centers[0]; double bd = dist[i, centers[0]];
            for (int j = 1; j < centers.Count; j++)
            {
                double d = dist[i, centers[j]];
                if (d < bd) { bd = d; bestC = centers[j]; }
            }
            assignment[i] = bestC;
            if (bd > radius) radius = bd;
        }

        return new KCenterResult(centers, assignment, radius, $"{Ns} n={n}, k={k}, radius={radius:G6}");
    }
}
