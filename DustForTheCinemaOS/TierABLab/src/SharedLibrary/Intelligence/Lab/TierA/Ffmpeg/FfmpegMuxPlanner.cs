// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — pure-static
// deterministic ffmpeg mux planner. Combines a silent video mp4
// with a voice WAV and a bgm WAV via filter_complex amix.
//
// Charter rules honoured:
//   #4 determinism : same (seed, paths, durationSeconds) →
//                    byte-equal FfmpegInvocation.
//   #5 reason-trace: Ns echoed.
//   #7 pure-static : stateless.
//   #12 honest     : real `amix` mixing on real WAV inputs against
//                    a real h264/yuv420p video. No silence-sub.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;

/// <summary>
/// Builds a deterministic <see cref="FfmpegInvocation"/> that mixes
/// voice + bgm onto an existing silent video. All three input
/// files are verified to exist at plan time. Output mp4 name folds
/// the seed hash for collision-stable filenames.
/// </summary>
public static class FfmpegMuxPlanner
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.ffmpeg.plan.mux";

    /// <summary>Planner version baked into the canonical hash.</summary>
    public const string PlannerVersion = "tierA.ffmpeg.mux.v1.A4";

    /// <summary>Voice gain — keep voice loud and clear.</summary>
    public const string VoiceVolume = "1.0";

    /// <summary>BGM gain — duck under voice during amix.</summary>
    public const string BgmVolume = "0.35";

    public static FfmpegInvocation Plan(
        string seed,
        string silentVideoPath,
        string voiceWavPath,
        string bgmWavPath,
        int durationSeconds,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(silentVideoPath);
        ArgumentNullException.ThrowIfNull(voiceWavPath);
        ArgumentNullException.ThrowIfNull(bgmWavPath);
        ArgumentNullException.ThrowIfNull(outputDirectory);
        if (!System.IO.File.Exists(silentVideoPath))
        {
            throw new System.IO.FileNotFoundException(
                $"{Ns}.video-missing={silentVideoPath}", silentVideoPath);
        }
        if (!System.IO.File.Exists(voiceWavPath))
        {
            throw new System.IO.FileNotFoundException(
                $"{Ns}.voice-missing={voiceWavPath}", voiceWavPath);
        }
        if (!System.IO.File.Exists(bgmWavPath))
        {
            throw new System.IO.FileNotFoundException(
                $"{Ns}.bgm-missing={bgmWavPath}", bgmWavPath);
        }
        if (durationSeconds is < 1 or > 60)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationSeconds),
                $"{Ns}.illegal-duration={durationSeconds}.range=[1,60]");
        }

        var seedHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"{PlannerVersion}|seed={seed}"), 32)
            .Digest;
        var outputName = $"muxed-{Convert.ToHexString(seedHash)[..8]
            .ToLowerInvariant()}.mp4";
        var outputPath = System.IO.Path.Combine(outputDirectory, outputName);

        // filter_complex: gate voice at 1.0, duck bgm to 0.35, amix.
        // duration=first locks the mix to the voice track length.
        var filter =
            $"[1:a]volume={VoiceVolume}[v];" +
            $"[2:a]volume={BgmVolume}[b];" +
            "[v][b]amix=inputs=2:duration=first[a]";

        var args = ImmutableArray.Create(
            "-y",
            "-nostdin",
            "-hide_banner",
            "-loglevel", "error",
            "-fflags", "+bitexact",
            "-flags:v", "+bitexact",
            "-flags:a", "+bitexact",
            "-i", silentVideoPath,
            "-i", voiceWavPath,
            "-i", bgmWavPath,
            "-filter_complex", filter,
            "-map", "0:v",
            "-map", "[a]",
            "-c:v", "copy",
            "-c:a", "aac",
            "-shortest",
            "-t", durationSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture),
            outputPath);

        var reason =
            $"{Ns}.plan.seed={seed}.dur={durationSeconds}." +
            $"video={System.IO.Path.GetFileName(silentVideoPath)}." +
            $"voice={System.IO.Path.GetFileName(voiceWavPath)}." +
            $"bgm={System.IO.Path.GetFileName(bgmWavPath)}." +
            $"voice-vol={VoiceVolume}.bgm-vol={BgmVolume}." +
            $"out={outputName}.planner={PlannerVersion}";

        return new FfmpegInvocation(args, filter, outputName, reason);
    }
}
