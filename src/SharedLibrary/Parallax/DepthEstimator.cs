using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Parallax;

/// <summary>
/// INNOVATION-LOCK Phase 4.1 — Depth estimation seam.
///
/// Real production swaps in MiDaS/ZoeDepth ONNX inference. The Fake
/// implementation here is byte-deterministic given the same
/// (imagePromptSeed, width, height) so the whole 2.5D pipeline can be
/// proven reproducible without GPU or external models. Depth values are
/// in [0,1] where 0 = nearest, 1 = farthest. Output is a row-major
/// width*height grid (single channel).
/// </summary>
public interface IDepthEstimator
{
    DepthMap Estimate(string imagePromptSeed, int width, int height);
}

public sealed record DepthMap(
    int Width,
    int Height,
    float[] Depth,         // row-major width*height, range [0,1]
    string ContentHash,    // hex Blake2b-style (we use SHA-256 here for determinism)
    string Reason);

/// <summary>
/// Deterministic fake depth estimator. Produces a smooth pseudo-depth
/// field combining a radial gradient (vignette) + low-frequency
/// trigonometric ridges seeded from the prompt-seed hash. The same
/// inputs always yield the exact same float[] and content hash.
/// </summary>
public sealed class FakeDepthEstimator : IDepthEstimator
{
    private const string Ns = "VL.cog.parallax.depth";

    public DepthMap Estimate(string imagePromptSeed, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(imagePromptSeed)) throw new ArgumentException("seed required.", nameof(imagePromptSeed));
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        int seed = StableSeed(imagePromptSeed);
        var rng = new Random(seed);

        // Pick low-freq sinusoid params deterministically.
        double k1 = 1.5 + rng.NextDouble() * 2.0;     // [1.5, 3.5]
        double k2 = 1.5 + rng.NextDouble() * 2.0;
        double phi1 = rng.NextDouble() * Math.Tau;
        double phi2 = rng.NextDouble() * Math.Tau;

        var depth = new float[width * height];
        double cx = (width - 1) / 2.0;
        double cy = (height - 1) / 2.0;
        double rmax = Math.Sqrt(cx * cx + cy * cy);
        double dMin = double.PositiveInfinity, dMax = double.NegativeInfinity;

        for (int y = 0; y < height; y++)
        {
            double v = (double)y / Math.Max(1, height - 1);
            for (int x = 0; x < width; x++)
            {
                double u = (double)x / Math.Max(1, width - 1);
                double r = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rmax;
                // Vignette + sinusoidal modulation -> [-2, 2] roughly.
                double raw = 0.55 * r
                           + 0.25 * Math.Sin(k1 * Math.Tau * u + phi1)
                           + 0.20 * Math.Cos(k2 * Math.Tau * v + phi2);
                if (raw < dMin) dMin = raw;
                if (raw > dMax) dMax = raw;
                depth[y * width + x] = (float)raw;
            }
        }

        // Normalise to [0,1].
        double range = Math.Max(1e-12, dMax - dMin);
        for (int i = 0; i < depth.Length; i++)
            depth[i] = (float)((depth[i] - dMin) / range);

        string hash = HashFloats(depth);
        return new DepthMap(width, height, depth, hash,
            $"{Ns} seed={seed} w={width} h={height} hash={hash[..12]}");
    }

    private static int StableSeed(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h;
        }
    }

    private static string HashFloats(float[] arr)
    {
        using var sha = SHA256.Create();
        var bytes = new byte[arr.Length * sizeof(float)];
        Buffer.BlockCopy(arr, 0, bytes, 0, bytes.Length);
        return Convert.ToHexString(sha.ComputeHash(bytes));
    }
}

/// <summary>
/// INNOVATION-LOCK Phase 4.2 — Layer extraction.
///
/// Splits a normalised depth map into three masks (FG, MG, BG) using
/// fixed depth thresholds. Returns mask coverage fractions; downstream
/// camera rig uses them to weight parallax displacement per layer.
/// </summary>
public static class LayerExtractor
{
    private const string Ns = "VL.cog.parallax.layers";

    public const float FgThreshold = 0.33f;   // depth < this -> foreground
    public const float MgThreshold = 0.66f;   // depth in [0.33, 0.66) -> midground

    public static LayerExtractionResult Extract(DepthMap depth)
    {
        if (depth is null) throw new ArgumentNullException(nameof(depth));
        int n = depth.Depth.Length;
        var fg = new byte[n];
        var mg = new byte[n];
        var bg = new byte[n];
        int fgN = 0, mgN = 0, bgN = 0;
        for (int i = 0; i < n; i++)
        {
            float d = depth.Depth[i];
            if (d < FgThreshold) { fg[i] = 1; fgN++; }
            else if (d < MgThreshold) { mg[i] = 1; mgN++; }
            else { bg[i] = 1; bgN++; }
        }
        return new LayerExtractionResult(
            depth.Width, depth.Height,
            fg, mg, bg,
            FgFraction: (double)fgN / n,
            MgFraction: (double)mgN / n,
            BgFraction: (double)bgN / n,
            Reason: $"{Ns} fg={fgN} mg={mgN} bg={bgN} (n={n})");
    }
}

public sealed record LayerExtractionResult(
    int Width,
    int Height,
    byte[] ForegroundMask,
    byte[] MidgroundMask,
    byte[] BackgroundMask,
    double FgFraction,
    double MgFraction,
    double BgFraction,
    string Reason);
