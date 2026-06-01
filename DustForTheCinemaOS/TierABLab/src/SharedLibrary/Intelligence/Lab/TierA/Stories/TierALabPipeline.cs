// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) — Tier-A
// Lab-Surface pipeline. Pure-static glue from a frozen
// TierALabStory + seed → deterministic MeaningBundle + AssetSlice
// → cached RenderSlice → (gated) real ffmpeg mp4 + sidecar.
//
// Charter rules honoured:
//   #4 determinism : all bundle/asset hashes derived via Blake2b
//                    over a canonical "story.v1|story={id}|..." key.
//   #5 reason-trace: Ns echoed.
//   #7 pure-static : stateless.
//   #12 honest scope: Resolve / ProduceCached spawn NOTHING.
//                     Only RenderToMp4 spawns ffmpeg (twice), and
//                     it's only called from the RUN_TIER_A_LAB=1
//                     gated test.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Cache;
using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.Lab.TierA.Frames;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Stories;

/// <summary>
/// Pure-static Tier-A Lab-Surface pipeline (D6 / E1.A6 closer).
/// </summary>
public static class TierALabPipeline
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.story.pipeline";

    /// <summary>Canonical key version for derived bundle/asset hashes.</summary>
    public const string KeyVersion = "story.v1";

    /// <summary>
    /// Build a deterministic <see cref="MeaningBundle"/> and
    /// <see cref="AssetSlice"/> pair for one (story, seed) pair.
    /// </summary>
    public static (MeaningBundle Bundle, AssetSlice Assets) Resolve(
        TierALabStory story, string seed)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(seed);

        var traceValue = HashHex(
            $"{KeyVersion}|story={story.Id}|trace|seed={seed}");
        var trace = new KernelTraceId(traceValue);
        var assetTraceHash = HashHex(
            $"{KeyVersion}|story={story.Id}|axis={story.DominantFieldAxisHint}|" +
            $"assets|seed={seed}");

        var bundle = new MeaningBundle(
            TraceId: trace,
            FieldHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|field|" +
                $"axis={story.DominantFieldAxisHint}|seed={seed}"),
            SymbolHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|symbol|seed={seed}"),
            WorldTickHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|world|seed={seed}"),
            TensorHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|tensor|seed={seed}"),
            BeatHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|beat|seed={seed}"),
            MusicHashHex: HashHex(
                $"{KeyVersion}|story={story.Id}|music|seed={seed}"),
            Reason:
                $"{Ns}.bundle.story={story.Id}." +
                $"axis={story.DominantFieldAxisHint}.seed={seed}");

        var assets = new AssetSlice(
            TraceId: trace,
            ResolvedAssetPaths: ImmutableArray.Create(
                $"lab-image/tierA/{story.Id}.png"),
            ResolutionReasons: ImmutableArray.Create(
                $"{Ns}.asset.synthetic.story={story.Id}"),
            ResolutionTraceHashHex: assetTraceHash,
            Reason: $"{Ns}.assets.story={story.Id}.seed={seed}");

        return (bundle, assets);
    }

    /// <summary>
    /// Produce a cached <see cref="RenderSlice"/> for one story+seed
    /// through the provided cached wrapper.
    /// </summary>
    public static RenderSlice ProduceCached(
        TierALabStory story,
        string seed,
        CachedRenderSliceProducer wrapped)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(wrapped);
        var (bundle, assets) = Resolve(story, seed);
        return wrapped.Produce(bundle, assets, seed);
    }

    /// <summary>
    /// Spawn real ffmpeg twice (silent video + amix mux) and return
    /// the muxed mp4 path + its file SHA-256 hex. Throws if either
    /// invocation exits non-zero. ONLY for gated tests.
    /// </summary>
    public static TierALabRenderArtefacts RenderToMp4(
        TierALabStory story,
        string seed,
        IFrameSource frameSource,
        IAudioSource voiceSource,
        IAudioSource bgmSource,
        IFfmpegProcessRunner runner,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(frameSource);
        ArgumentNullException.ThrowIfNull(voiceSource);
        ArgumentNullException.ThrowIfNull(bgmSource);
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(outputDirectory);

        System.IO.Directory.CreateDirectory(outputDirectory);

        var frame = frameSource.Produce(seed, story.WidthPx, story.HeightPx);
        if (frame.FramePaths.IsDefaultOrEmpty)
        {
            throw new InvalidOperationException(
                $"{Ns}.empty-frame-source.story={story.Id}.seed={seed}");
        }
        var voice = voiceSource.Produce(seed, story.DurationSeconds * 1000);
        var bgm = bgmSource.Produce(seed, story.DurationSeconds * 1000);

        // Step 1: silent kenburns mp4.
        var videoInv = FfmpegKenBurnsImagePlanner.Plan(
            seed: seed,
            inputImagePath: frame.FramePaths[0],
            durationSeconds: story.DurationSeconds,
            widthPx: story.WidthPx,
            heightPx: story.HeightPx,
            fps: story.Fps,
            outputDirectory: outputDirectory);
        var videoResult = runner.Run(videoInv);
        if (videoResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{Ns}.silent-video-failed.exit={videoResult.ExitCode}." +
                $"reason={videoResult.Reason}");
        }

        // Step 2: real amix mux.
        var muxInv = FfmpegMuxPlanner.Plan(
            seed: seed,
            silentVideoPath: videoResult.OutputPath,
            voiceWavPath: voice.FilePath,
            bgmWavPath: bgm.FilePath,
            durationSeconds: story.DurationSeconds,
            outputDirectory: outputDirectory);
        var muxResult = runner.Run(muxInv);
        if (muxResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{Ns}.mux-failed.exit={muxResult.ExitCode}." +
                $"reason={muxResult.Reason}");
        }

        // Archive: rename the muxed file to a story-tagged path for
        // the DoD "Sample archive" axis. We use a temp-dir archive,
        // NOT samples/tier-a/ — that path is op-WIP.
        var archivePath = System.IO.Path.Combine(
            outputDirectory, $"{story.Id}.mp4");
        if (System.IO.File.Exists(archivePath))
        {
            System.IO.File.Delete(archivePath);
        }
        System.IO.File.Copy(muxResult.OutputPath, archivePath);

        var mp4Bytes = System.IO.File.ReadAllBytes(archivePath);
        var mp4Sha256 = Convert.ToHexString(SHA256.HashData(mp4Bytes));

        return new TierALabRenderArtefacts(
            FrameContentHashHex: frame.ContentHashHex,
            VoiceContentHashHex: voice.ContentHashHex,
            BgmContentHashHex: bgm.ContentHashHex,
            Mp4Path: archivePath,
            Mp4Sha256Hex: mp4Sha256,
            Mp4SizeBytes: mp4Bytes.LongLength,
            Reason:
                $"{Ns}.rendered.story={story.Id}.seed={seed}." +
                $"frame-prefix={frame.ContentHashHex[..8]}." +
                $"voice-prefix={voice.ContentHashHex[..8]}." +
                $"bgm-prefix={bgm.ContentHashHex[..8]}." +
                $"mp4-sha256-prefix={mp4Sha256[..8]}." +
                $"mp4-bytes={mp4Bytes.LongLength}");
    }

    private static string HashHex(string canonical)
    {
        var bytes = Encoding.UTF8.GetBytes(canonical);
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }
}

/// <summary>
/// Result of <see cref="TierALabPipeline.RenderToMp4"/>.
/// </summary>
public sealed record TierALabRenderArtefacts(
    string FrameContentHashHex,
    string VoiceContentHashHex,
    string BgmContentHashHex,
    string Mp4Path,
    string Mp4Sha256Hex,
    long Mp4SizeBytes,
    string Reason);
