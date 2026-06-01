// RCOS-L8 — Deterministic CPU-side heightmap synth + look-dev scoring.
//
// Generates a Voronoi-perturbed value-noise heightmap keyed by
// (jobId, worldId, seedHash, scale). Pure C#, no Blender. The
// heightmap is what feeds (a) the Blender Geometry Nodes script
// (terrain mesh source) and (b) the look-dev preview score.
//
// Reason-trace: cinema.rcos.world.terrain

using System;
using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.WorldSynthesis.V1;

public static class DeterministicHeightmap
{
    public const string Ns = "cinema.rcos.world.terrain";

    /// <summary>
    /// Generate a deterministic 16-bit greyscale heightmap of the given size.
    /// Values are uniform 0..65535. Pure function of (seedMaterial, w, h).
    /// </summary>
    public static ushort[,] Generate(string seedMaterial, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(seedMaterial)) throw new ArgumentException($"{Ns}|seed-empty", nameof(seedMaterial));
        if (width <= 0 || width > 4096) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0 || height > 4096) throw new ArgumentOutOfRangeException(nameof(height));

        // Two seed digests give us 64 bytes of independent material — used
        // for the value-noise (8-bit gradient grid) and the Voronoi feature
        // point distribution.
        var dValue = Blake2bHash.Hash(Encoding.UTF8.GetBytes(Ns + ".value:" + seedMaterial), 32).Digest;
        var dVoronoi = Blake2bHash.Hash(Encoding.UTF8.GetBytes(Ns + ".voronoi:" + seedMaterial), 32).Digest;

        const int GridSize = 16; // 16x16 corner-noise lattice.
        var lattice = new byte[GridSize * GridSize];
        for (int i = 0; i < lattice.Length; i++)
            lattice[i] = dValue[i % dValue.Length];

        // 8 Voronoi feature points across [0..1]^2 — first 16 bytes form 8 (x,y) pairs.
        Span<float> fxs = stackalloc float[8];
        Span<float> fys = stackalloc float[8];
        for (int i = 0; i < 8; i++)
        {
            fxs[i] = dVoronoi[i * 2] / 255f;
            fys[i] = dVoronoi[i * 2 + 1] / 255f;
        }

        var pixels = new ushort[height, width];
        float invW = 1f / width;
        float invH = 1f / height;

        for (int y = 0; y < height; y++)
        {
            float ny = y * invH;
            for (int x = 0; x < width; x++)
            {
                float nx = x * invW;

                // Bilinear value-noise sample.
                float gx = nx * (GridSize - 1);
                float gy = ny * (GridSize - 1);
                int x0 = (int)gx;
                int y0 = (int)gy;
                int x1 = x0 + 1; if (x1 >= GridSize) x1 = GridSize - 1;
                int y1 = y0 + 1; if (y1 >= GridSize) y1 = GridSize - 1;
                float fx = gx - x0;
                float fy = gy - y0;
                float v00 = lattice[y0 * GridSize + x0];
                float v10 = lattice[y0 * GridSize + x1];
                float v01 = lattice[y1 * GridSize + x0];
                float v11 = lattice[y1 * GridSize + x1];
                float vx0 = v00 + (v10 - v00) * fx;
                float vx1 = v01 + (v11 - v01) * fx;
                float vNoise = vx0 + (vx1 - vx0) * fy; // 0..255

                // Voronoi distance (nearest point), normalised to 0..1.
                float dMin = float.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    float ddx = nx - fxs[i];
                    float ddy = ny - fys[i];
                    float dd = ddx * ddx + ddy * ddy;
                    if (dd < dMin) dMin = dd;
                }
                float vorN = MathF.Min(1f, MathF.Sqrt(dMin) * 1.414f); // 0..~1

                // Mix: 60% noise hills, 40% voronoi ridges (1 - distance = ridge).
                float ridge = 1f - vorN;
                float h = vNoise / 255f * 0.6f + ridge * 0.4f;
                if (h < 0f) h = 0f; else if (h > 1f) h = 1f;
                pixels[y, x] = (ushort)(h * 65535f);
            }
        }
        return pixels;
    }

    /// <summary>Hash a heightmap deterministically (row-major UInt16BE).</summary>
    public static string Hash(ushort[,] pixels)
    {
        int h = pixels.GetLength(0);
        int w = pixels.GetLength(1);
        var bytes = new byte[w * h * 2];
        int k = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                ushort v = pixels[y, x];
                bytes[k++] = (byte)(v >> 8);
                bytes[k++] = (byte)(v & 0xFF);
            }
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    /// <summary>Compute terrain statistics over a heightmap (min/max/mean elevation, roughness).</summary>
    public static (int minMillis, int maxMillis, int meanMillis, int roughnessThousandths) ComputeStats(
        ushort[,] pixels, int minElevationMillis, int maxElevationMillis)
    {
        int h = pixels.GetLength(0);
        int w = pixels.GetLength(1);
        if (maxElevationMillis <= minElevationMillis)
            throw new ArgumentException($"{Ns}|elevation-range-degenerate");

        long sum = 0;
        ushort lo = ushort.MaxValue, hi = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var v = pixels[y, x];
                sum += v;
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
        long count = (long)w * h;
        long mean = sum / count;

        // Roughness = mean absolute neighbour delta / 65535 → 0..1000.
        long absDelta = 0;
        long deltaCount = 0;
        for (int y = 0; y < h; y++)
            for (int x = 1; x < w; x++)
            {
                int dx = pixels[y, x] - pixels[y, x - 1];
                absDelta += dx < 0 ? -dx : dx;
                deltaCount++;
            }
        int rough = deltaCount == 0 ? 0 : (int)((absDelta * 1000) / (deltaCount * 65535));
        if (rough > 1000) rough = 1000;

        int range = maxElevationMillis - minElevationMillis;
        return (
            minMillis: minElevationMillis + (int)((long)lo * range / 65535),
            maxMillis: minElevationMillis + (int)((long)hi * range / 65535),
            meanMillis: minElevationMillis + (int)(mean * range / 65535),
            roughnessThousandths: rough);
    }

    /// <summary>Encode an 8-bit downsampled PGM (binary P5) of the heightmap. Portable view-source artefact.</summary>
    public static byte[] EncodePgm8(ushort[,] pixels, int targetWidth, int targetHeight)
    {
        int sh = pixels.GetLength(0);
        int sw = pixels.GetLength(1);
        if (targetWidth <= 0 || targetHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetWidth));

        var header = Encoding.ASCII.GetBytes(string.Format(
            CultureInfo.InvariantCulture, "P5\n{0} {1}\n255\n", targetWidth, targetHeight));
        var body = new byte[targetWidth * targetHeight];
        for (int ty = 0; ty < targetHeight; ty++)
        {
            int sy = (int)((long)ty * sh / targetHeight);
            for (int tx = 0; tx < targetWidth; tx++)
            {
                int sx = (int)((long)tx * sw / targetWidth);
                body[ty * targetWidth + tx] = (byte)(pixels[sy, sx] >> 8);
            }
        }
        var output = new byte[header.Length + body.Length];
        Buffer.BlockCopy(header, 0, output, 0, header.Length);
        Buffer.BlockCopy(body, 0, output, header.Length, body.Length);
        return output;
    }
}
