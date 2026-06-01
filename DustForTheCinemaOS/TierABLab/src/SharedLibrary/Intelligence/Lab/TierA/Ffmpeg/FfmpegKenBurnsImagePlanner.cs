// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — pure-static
// deterministic ken-burns invocation planner for an image-sourced
// pipeline. Uses `-loop 1 -i {image}` instead of D2's lavfi color
// source, then chains the same deterministic `zoompan` motion.
//
// Charter rules honoured:
//   #4 determinism : same (seed, imagePath, dim, fps, dur) →
//                    byte-equal FfmpegInvocation.
//   #5 reason-trace: Ns echoed.
//   #7 pure-static : stateless.
//   #12 honest     : single still image, ffmpeg loops it; the
//                    motion lives in zoompan. No external libs.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Builds a deterministic <see cref="FfmpegInvocation"/> that drives
/// a ken-burns animation off a real image input file. The image is
/// expected to exist on disk at plan time — the planner verifies
/// existence so callers can't drift a stale path into a real spawn.
/// </summary>
public static class FfmpegKenBurnsImagePlanner
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.ffmpeg.plan.image";

    /// <summary>Planner version baked into the canonical hash.</summary>
    public const string PlannerVersion = "tierA.ffmpeg.kenburns.image.v1.A3";

    public static FfmpegInvocation Plan(
        string seed,
        string inputImagePath,
        int durationSeconds,
        int widthPx,
        int heightPx,
        int fps,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(inputImagePath);
        ArgumentNullException.ThrowIfNull(outputDirectory);
        if (!System.IO.File.Exists(inputImagePath))
        {
            throw new System.IO.FileNotFoundException(
                $"{Ns}.input-missing={inputImagePath}", inputImagePath);
        }
        if (durationSeconds is < 1 or > 60)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationSeconds),
                $"{Ns}.illegal-duration={durationSeconds}.range=[1,60]");
        }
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
        if (fps is < 1 or > 60)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fps),
                $"{Ns}.illegal-fps={fps}.range=[1,60]");
        }

        var seedHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"{PlannerVersion}|seed={seed}"), 32)
            .Digest;
        var zoomBucket = seedHash[0] % 8;
        var panBucket = seedHash[1] % 8;
        var zoomEnd = 1.10 + (zoomBucket * 0.05);
        var panX = panBucket;

        var outputName = $"kenburns-image-{Convert.ToHexString(seedHash)[..8]
            .ToLowerInvariant()}.mp4";
        var outputPath = System.IO.Path.Combine(
            outputDirectory, outputName);

        var totalFrames = durationSeconds * fps;
        // zoompan operates on the looped image; we set s=WxH on the
        // zoompan output and rely on -t to bound the duration.
        var filter =
            $"zoompan=z='min(zoom+0.0015,{zoomEnd.ToString("0.0000",
                System.Globalization.CultureInfo.InvariantCulture)})':" +
            $"x='if(gte(zoom,1.0),x+{panX},x)':y='ih/2-(ih/zoom/2)':" +
            $"d={totalFrames}:s={widthPx}x{heightPx}:fps={fps}";

        var args = ImmutableArray.Create(
            "-y",
            "-nostdin",
            "-hide_banner",
            "-loglevel", "error",
            "-fflags", "+bitexact",
            "-flags:v", "+bitexact",
            "-flags:a", "+bitexact",
            "-loop", "1",
            "-i", inputImagePath,
            "-vf", filter,
            "-vcodec", "libx264",
            "-preset", "medium",
            "-tune", "stillimage",
            "-pix_fmt", "yuv420p",
            "-an",
            "-t", durationSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            outputPath);

        var reason =
            $"{Ns}.plan.seed={seed}.dur={durationSeconds}." +
            $"dim={widthPx}x{heightPx}.fps={fps}." +
            $"zoom-end={zoomEnd.ToString("0.00",
                System.Globalization.CultureInfo.InvariantCulture)}." +
            $"pan-x={panX}.in={System.IO.Path.GetFileName(inputImagePath)}." +
            $"out={outputName}.planner={PlannerVersion}";

        return new FfmpegInvocation(args, filter, outputName, reason);
    }
}
