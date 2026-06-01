// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — deterministic
// procedural gradient frame source. Pure BCL — no ImageSharp,
// SkiaSharp, or System.Drawing dependency. Emits PPM P6 binary
// images (which ffmpeg reads natively without a decoder library).
//
// Charter rules honoured:
//   #4 determinism : same (seed, w, h) → byte-equal pixel stream
//                    (and therefore byte-equal PPM file).
//   #5 reason-trace: Ns echoed.
//   #6/#7         : sealed class, no mutable state on instance.
//   #12 honest    : the image is a mathematical diagonal RGB
//                   gradient — REAL generated content, not stock,
//                   not hardcoded. NOT semantic (gpt-image-1.5 lands
//                   in a future env-gated adapter behind the same
//                   IFrameSource contract).

using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Frames;

/// <summary>
/// Writes a single seed-driven diagonal-gradient PPM P6 frame to
/// disk and returns its path plus the Blake2b-256 of the raw RGB
/// pixel byte stream.
/// </summary>
public sealed class ProceduralGradientFrameSource : IFrameSource
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.frames.gradient";

    /// <summary>Stable source-version tag baked into the file name.</summary>
    public const string FrameSourceVersion = "tierA.frames.gradient.v1.A3";

    private readonly string _outputDirectory;

    public ProceduralGradientFrameSource(string? outputDirectory = null)
    {
        _outputDirectory = outputDirectory
            ?? System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "bcp-cinema-frames");
    }

    public FrameSourceResult Produce(string seed, int widthPx, int heightPx)
    {
        ArgumentNullException.ThrowIfNull(seed);
        if (widthPx is < 64 or > 1920 || (widthPx & 1) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(widthPx),
                $"{Ns}.illegal-width={widthPx}.range=[64,1920].even");
        }
        if (heightPx is < 64 or > 1080 || (heightPx & 1) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(heightPx),
                $"{Ns}.illegal-height={heightPx}.range=[64,1080].even");
        }

        // Two seed-derived bytes drive the gradient direction and
        // colour bias so distinct seeds produce visibly distinct
        // frames (anti-stuck).
        var seedHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"{FrameSourceVersion}|seed={seed}"), 32)
            .Digest;
        byte rBias = seedHash[0];
        byte gBias = seedHash[1];
        byte bBias = seedHash[2];
        // Scales control how fast the gradient changes across the
        // image; small integer set so all hosts compute identically.
        int rScale = 1 + (seedHash[3] % 4);   // 1..4
        int gScale = 1 + (seedHash[4] % 4);
        int bScale = 1 + (seedHash[5] % 4);

        // Build the raw RGB pixel stream first. This is the byte
        // sequence the ContentHashHex commits to — independent of
        // PPM headers or filename.
        var pixelBytes = new byte[widthPx * heightPx * 3];
        int idx = 0;
        for (int y = 0; y < heightPx; y++)
        {
            for (int x = 0; x < widthPx; x++)
            {
                pixelBytes[idx++] = (byte)((rBias + (x * rScale)) & 0xFF);
                pixelBytes[idx++] = (byte)((gBias + (y * gScale)) & 0xFF);
                pixelBytes[idx++] = (byte)((bBias + ((x + y) * bScale)) & 0xFF);
            }
        }
        var contentHash = Blake2bHash.Hash(pixelBytes, 32).Digest;
        var contentHashHex = Convert.ToHexString(contentHash);

        // Filename folds in the seed hash so cross-seed files don't
        // collide. PPM P6 — magic "P6\n", "W H\n", "255\n", then raw
        // RGB. All separators ASCII "\n" — host-independent.
        var fileName = $"gradient-{Convert.ToHexString(seedHash)[..8]
            .ToLowerInvariant()}-{widthPx}x{heightPx}.ppm";
        System.IO.Directory.CreateDirectory(_outputDirectory);
        var filePath = System.IO.Path.Combine(_outputDirectory, fileName);

        var header = Encoding.ASCII.GetBytes(
            $"P6\n{widthPx} {heightPx}\n255\n");
        using (var fs = System.IO.File.Create(filePath))
        {
            fs.Write(header, 0, header.Length);
            fs.Write(pixelBytes, 0, pixelBytes.Length);
        }

        var paths = System.Collections.Immutable.ImmutableArray.Create(filePath);
        var reason =
            $"{Ns}.produce.seed={seed}.dim={widthPx}x{heightPx}." +
            $"content-prefix={contentHashHex[..8]}." +
            $"source={FrameSourceVersion}.bytes={pixelBytes.Length}.fake=false";
        return new FrameSourceResult(paths, contentHashHex, reason);
    }
}
