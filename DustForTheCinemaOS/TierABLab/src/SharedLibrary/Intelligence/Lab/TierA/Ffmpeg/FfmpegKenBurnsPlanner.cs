// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — pure-static
// deterministic ken-burns invocation planner.
//
// Pure-static, stateless (Lock-Practice Charter rule #7).
// Ns = "cinema.dev.tierA.ffmpeg.plan" echoed in every Reason
// (charter #5). Same inputs ⇒ byte-equal FfmpegInvocation
// (charter #4 determinism).
//
// HONEST SCOPE (charter #12):
//   - The source is a deterministic lavfi `color` clip — no external
//     image fixture is required for D2. Real gpt-image-1.5 frames
//     land at A3.
//   - "Ken-burns" here means a `zoompan` filter with deterministic
//     coefficients derived from the seed. The motion is real motion,
//     just on a flat colour source until A3 wires real frames.
//   - Output filename is derived from Blake2b(seed||"ffmpeg.kenburns")
//     so it is collision-stable and seed-traceable.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Builds a deterministic <see cref="FfmpegInvocation"/> for a
/// ken-burns animation against a `lavfi color` source. No process
/// is spawned; this is pure planning.
/// </summary>
public static class FfmpegKenBurnsPlanner
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.ffmpeg.plan";

    /// <summary>Producer/planner version baked into the canonical hash.</summary>
    public const string PlannerVersion = "tierA.ffmpeg.kenburns.v1.A2";

    /// <summary>
    /// Build a deterministic invocation. All numeric inputs are
    /// validated and clamped to charter-safe ranges so a hostile
    /// caller cannot drive ffmpeg into a non-bit-exact regime.
    /// </summary>
    public static FfmpegInvocation Plan(
        string seed,
        int durationSeconds,
        int widthPx,
        int heightPx,
        int fps,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(outputDirectory);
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

        // Deterministic ken-burns motion derived from seed. Two
        // bytes of the seed hash drive zoom-end and pan-end so
        // different seeds get visibly different motion.
        var seedHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"{PlannerVersion}|seed={seed}"), 32)
            .Digest;
        var zoomBucket = seedHash[0] % 8;          // 0..7
        var panBucket = seedHash[1] % 8;           // 0..7
        // Zoom from 1.00 to 1.10..1.45 in 0.05 steps.
        var zoomEnd = 1.10 + (zoomBucket * 0.05);
        // Pan offset 0..7 px per second.
        var panX = panBucket;

        var outputName = $"kenburns-{Convert.ToHexString(seedHash)[..8]
            .ToLowerInvariant()}.mp4";
        var outputPath = System.IO.Path.Combine(
            outputDirectory, outputName);

        var totalFrames = durationSeconds * fps;
        // zoompan filter — bit-exact, deterministic motion curve.
        var filter =
            $"color=c=black:s={widthPx}x{heightPx}:d={durationSeconds}:r={fps}," +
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
            "-f", "lavfi",
            "-i", filter,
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
            $"pan-x={panX}.out={outputName}.planner={PlannerVersion}";

        return new FfmpegInvocation(args, filter, outputName, reason);
    }
}
