using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PageRankReport(
    IReadOnlyList<double> Ranks,
    int Iterations,
    double FinalDelta,
    double Damping,
    int VertexCount,
    bool Converged,
    string Reason);

public static class PageRankProjector
{
    private const string Ns = "VL.cog.pagerank";

    /// <summary>Power-iteration PageRank with teleportation:
    /// r_{t+1} = d M r_t + (1-d)/N e + d (sum_{i: dangling} r_t[i]) / N e.
    /// Returns once max |r_{t+1} - r_t| &lt; tolerance or maxIter reached.</summary>
    public static PageRankReport Run(
        int vertexCount,
        IReadOnlyList<(int From, int To)> edges,
        double damping = 0.85,
        double tolerance = 1e-8,
        int maxIterations = 200)
    {
        if (vertexCount <= 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (edges is null) throw new ArgumentNullException(nameof(edges));
        if (damping <= 0.0 || damping >= 1.0) throw new ArgumentOutOfRangeException(nameof(damping));
        if (tolerance <= 0.0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (maxIterations <= 0) throw new ArgumentOutOfRangeException(nameof(maxIterations));

        // Build out-adjacency and out-degree.
        var outAdj = new List<int>[vertexCount];
        for (int i = 0; i < vertexCount; i++) outAdj[i] = new List<int>();
        for (int e = 0; e < edges.Count; e++)
        {
            var (f, t) = edges[e];
            if (f < 0 || f >= vertexCount || t < 0 || t >= vertexCount)
                throw new ArgumentOutOfRangeException(nameof(edges), $"edge {e} out of range");
            outAdj[f].Add(t);
        }

        double n = vertexCount;
        var r = new double[vertexCount];
        var rNext = new double[vertexCount];
        for (int i = 0; i < vertexCount; i++) r[i] = 1.0 / n;

        int iter = 0;
        double delta = double.PositiveInfinity;
        bool converged = false;

        while (iter < maxIterations)
        {
            iter++;

            // Dangling mass = sum of r[i] where out-degree(i) == 0.
            double dangling = 0.0;
            for (int i = 0; i < vertexCount; i++)
                if (outAdj[i].Count == 0) dangling += r[i];

            double baseTerm = (1.0 - damping) / n + damping * dangling / n;
            for (int i = 0; i < vertexCount; i++) rNext[i] = baseTerm;

            // Distribute incoming mass.
            for (int i = 0; i < vertexCount; i++)
            {
                int deg = outAdj[i].Count;
                if (deg == 0) continue;
                double share = damping * r[i] / deg;
                var nbrs = outAdj[i];
                for (int k = 0; k < deg; k++) rNext[nbrs[k]] += share;
            }

            // L1 / L_inf delta — use L_inf for tolerance check.
            delta = 0.0;
            for (int i = 0; i < vertexCount; i++)
            {
                double d = Math.Abs(rNext[i] - r[i]);
                if (d > delta) delta = d;
            }

            (r, rNext) = (rNext, r);

            if (delta < tolerance) { converged = true; break; }
        }

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} V={1}, d={2}, iters={3}, delta={4:G6}, conv={5}",
            Ns, vertexCount, damping, iter, delta, converged);
        return new PageRankReport(r, iter, delta, damping, vertexCount, converged, reason);
    }
}
