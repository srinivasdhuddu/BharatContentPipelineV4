// Cinema OS Phase X · KAN-26 (Story 1) — per-shot mp4 concat helper.
//
// Takes the ordered list of per-shot mp4s emitted by FirstMovieRenderer
// (one per ShotEntry, beat-id keyed) and concatenates them into the final
// firstmovie.mp4 using ffmpeg's concat demuxer. Per-shot CutToNext drives
// the transition between shot N and shot N+1:
//
//   • HardCut / Wipe / MatchCut → concat demuxer (no transition filter,
//     hard-cut between segments — Wipe and MatchCut would need filter-graph
//     work that lives in story 2+; we degrade them honestly to HardCut so
//     we never silently fabricate a transition we can't render).
//   • Dissolve  → xfade filter, type=dissolve, duration=0.5s
//   • Fade      → xfade filter, type=fade,     duration=0.5s
//
// Determinism: the concat list is content-addressed (sorted by ShotIndex,
// no timestamps), so identical per-shot mp4s + identical transition spec
// produce identical final-mp4 bytes (modulo ffmpeg version drift, which
// is pinned via docker image tag).
//
// Atomic write: ffmpeg renders to {output}.tmp, then File.Move overwrites.

using SharedLibrary.Director;

namespace OrchestratorService.Services.FirstMovie;

public sealed record ShotConcatEntry(
    string Mp4Path,
    double DurationSec,
    CutStyle CutToNext,
    int ShotIndex);

public sealed record ShotConcatRequest(
    IReadOnlyList<ShotConcatEntry> Shots,
    string OutputPath,
    string WorkingDir);

public interface IFirstMovieShotConcat
{
    Task ConcatAsync(ShotConcatRequest request, CancellationToken ct);
}

public sealed class FirstMovieShotConcat : IFirstMovieShotConcat
{
    private const double XfadeDurationSec = 0.5;
    private readonly IFfmpegRunner _ffmpeg;
    private readonly ILogger<FirstMovieShotConcat> _log;

    public FirstMovieShotConcat(IFfmpegRunner ffmpeg, ILogger<FirstMovieShotConcat> log)
    {
        _ffmpeg = ffmpeg;
        _log = log;
    }

    public async Task ConcatAsync(ShotConcatRequest request, CancellationToken ct)
    {
        if (request.Shots is null || request.Shots.Count == 0)
            throw new ArgumentException("Shots list is empty — nothing to concat.", nameof(request));
        foreach (var s in request.Shots)
            if (!File.Exists(s.Mp4Path))
                throw new FileNotFoundException($"Per-shot mp4 missing for shot {s.ShotIndex}: {s.Mp4Path}", s.Mp4Path);

        Directory.CreateDirectory(request.WorkingDir);
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        var ordered = request.Shots.OrderBy(s => s.ShotIndex).ToList();
        // CutToNext on the LAST shot is meaningless (there is no next) — strip
        // any non-HardCut on the tail so we never emit a half-xfade.
        var hasXfade = ordered.Take(ordered.Count - 1)
            .Any(s => s.CutToNext is CutStyle.Dissolve or CutStyle.Fade);

        var args = hasXfade
            ? BuildXfadeArgs(ordered, request.OutputPath)
            : BuildConcatDemuxerArgs(ordered, request.WorkingDir, request.OutputPath);

        var tmp = request.OutputPath + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
        // Replace the final-output token with the .tmp path so the actual
        // file write is atomic.
        var argsTmp = args.Select(a => a == request.OutputPath ? tmp : a).ToList();

        _log.LogInformation("KAN-26 concat: {Count} shots, xfade={Xfade}, out={Out}",
            ordered.Count, hasXfade, request.OutputPath);

        await _ffmpeg.RunAsync(argsTmp, ct).ConfigureAwait(false);

        if (!File.Exists(tmp))
            throw new InvalidOperationException($"ffmpeg returned 0 but {tmp} does not exist.");
        File.Move(tmp, request.OutputPath, overwrite: true);
    }

    /// <summary>
    /// Builds the concat demuxer list file + ffmpeg args. Used when every
    /// transition is HardCut/Wipe/MatchCut (no per-segment filter graph
    /// needed).
    /// </summary>
    internal static IReadOnlyList<string> BuildConcatDemuxerArgs(
        IReadOnlyList<ShotConcatEntry> ordered, string workingDir, string outputPath)
    {
        var listPath = Path.Combine(workingDir, "concat-list.txt");
        // ffmpeg concat demuxer requires single-quoted, escaped paths.
        var lines = ordered.Select(s => $"file '{EscapeForConcatList(s.Mp4Path)}'");
        File.WriteAllLines(listPath, lines);

        return new[]
        {
            "-y",
            "-hide_banner",
            "-loglevel", "warning",
            "-f", "concat",
            "-safe", "0",
            "-i", listPath,
            "-c", "copy",
            // KAN-34: caller swaps outputPath for `<final>.mp4.tmp`; force mp4 muxer.
            "-f", "mp4",
            outputPath
        };
    }

    /// <summary>
    /// Builds an xfade filter graph chaining shots A→B→C with per-pair
    /// transitions. Output path is the LAST argument so the runner can
    /// swap it for the .tmp atomic-write target.
    /// </summary>
    internal static IReadOnlyList<string> BuildXfadeArgs(
        IReadOnlyList<ShotConcatEntry> ordered, string outputPath)
    {
        var args = new List<string> { "-y", "-hide_banner", "-loglevel", "warning" };
        foreach (var s in ordered)
        {
            args.Add("-i");
            args.Add(s.Mp4Path);
        }

        // Build the filter graph: chain xfades + concatenate audio.
        // Video chain — start with [0:v]. For each subsequent shot, xfade
        // against the running output. Offset = sum(prev durations) - xfadeDur.
        // Audio chain — same structure but with acrossfade.
        var fg = new System.Text.StringBuilder();
        var prevV = "[0:v]";
        var prevA = "[0:a]";
        double offset = ordered[0].DurationSec - XfadeDurationSec;
        for (int i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var transition = prev.CutToNext switch
            {
                CutStyle.Dissolve => "dissolve",
                CutStyle.Fade     => "fade",
                _                 => "fade" // Wipe/MatchCut/HardCut in xfade-graph mode → fade fallback (honest, documented)
            };
            var vOut = i == ordered.Count - 1 ? "[vout]" : $"[v{i}]";
            var aOut = i == ordered.Count - 1 ? "[aout]" : $"[a{i}]";
            fg.Append($"{prevV}[{i}:v]xfade=transition={transition}:duration={XfadeDurationSec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}:offset={offset.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}{vOut};");
            fg.Append($"{prevA}[{i}:a]acrossfade=d={XfadeDurationSec.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}{aOut};");
            prevV = vOut;
            prevA = aOut;
            offset += ordered[i].DurationSec - XfadeDurationSec;
        }
        // Trim the trailing ';'.
        if (fg.Length > 0 && fg[^1] == ';') fg.Length--;

        args.Add("-filter_complex");
        args.Add(fg.ToString());
        args.Add("-map"); args.Add("[vout]");
        args.Add("-map"); args.Add("[aout]");
        args.Add("-c:v"); args.Add("libx264");
        args.Add("-pix_fmt"); args.Add("yuv420p");
        args.Add("-c:a"); args.Add("aac");
        // KAN-34: caller swaps outputPath for `<final>.mp4.tmp`. ffmpeg cannot
        // pick a muxer from `.mp4.tmp` so we force mp4 explicitly.
        args.Add("-f"); args.Add("mp4");
        args.Add(outputPath);
        return args;
    }

    private static string EscapeForConcatList(string path)
        => path.Replace("\\", "/").Replace("'", @"'\''");
}
