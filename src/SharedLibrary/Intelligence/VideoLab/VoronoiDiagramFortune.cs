using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record VoronoiResult(
    int[,] Assignment,
    string Reason);

/// <summary>
/// Naive nearest-site Voronoi diagram on a regular grid. Given n
/// generator sites and a (W x H) sampling grid, each cell is
/// assigned to the index of its closest site under squared
/// Euclidean distance. Cost is O(W H n); this models the discrete
/// Voronoi tessellation that Fortune's sweep produces in continuous
/// form.
/// </summary>
public static class VoronoiDiagramFortune
{
    private const string Ns = "VL.cog.voronoi";

    public static VoronoiResult Compute((double X, double Y)[] sites, int width, int height, double scaleX = 1.0, double scaleY = 1.0)
    {
        if (sites is null) throw new ArgumentNullException(nameof(sites));
        if (sites.Length == 0) throw new ArgumentException("No sites.", nameof(sites));
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        var assign = new int[width, height];
        for (int i = 0; i < width; i++)
        {
            double x = i * scaleX;
            for (int j = 0; j < height; j++)
            {
                double y = j * scaleY;
                int best = 0;
                double bestD = double.PositiveInfinity;
                for (int k = 0; k < sites.Length; k++)
                {
                    double dx = x - sites[k].X, dy = y - sites[k].Y;
                    double d = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = k; }
                }
                assign[i, j] = best;
            }
        }
        return new VoronoiResult(assign, $"{Ns} sites={sites.Length}, grid={width}x{height}");
    }
}
