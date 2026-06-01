// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — Tier-A
// Lab-Surface producer that composes a frame source + two audio
// sources (voice + bgm) and plans the silent-video + mux ffmpeg
// invocations. Produces a slice whose manifest folds in the
// content hashes of all THREE on-disk assets.
//
// Charter rules honoured:
//   #4 determinism  : same (bundle, asset, seed) → byte-equal
//                     ManifestJsonHex. Manifest binds to
//                     frame.ContentHashHex, voice.ContentHashHex,
//                     bgm.ContentHashHex — tampering any of the
//                     three breaks the slice hash.
//   #5 reason-trace : Ns echoed; three content prefixes echoed.
//   #7              : sealed class, no mutable state on instance.
//   #12 honest scope: Produce() writes 3 real files (frame, voice,
//                     bgm) to disk. It does NOT spawn ffmpeg.
//                     The two invocations (silent video + mux)
//                     are planned and hashed only. Real spawn is
//                     gated by RUN_FFMPEG_LAB=1 end-to-end test.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.Lab.TierA.Frames;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA;

/// <summary>
/// Stage-1 Development Tier-A Lab-Surface producer wired to a real
/// <see cref="IFrameSource"/> + two real <see cref="IAudioSource"/>s
/// (voice + bgm). Engine = <c>ffmpeg-kenburns</c> (no engine
/// widening). ScriptSource = <c>procedural-gradient-frames-with-audio</c>
/// (new contract entry — see <see cref="RenderSliceContract.LegalScriptSources"/>).
/// </summary>
public sealed class TierAVoicedBgmLabProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.lab.voiced-bgm";

    /// <summary>Stable producer-version tag baked into the canonical hash.</summary>
    public const string ProducerVersion = "tierA.lab.voiced-bgm.v1.A4";

    /// <summary>Engine identifier (still ffmpeg-kenburns — no widening).</summary>
    public const string EngineName = "ffmpeg-kenburns";

    /// <summary>Honest ScriptSource tag for this audio-bearing producer.</summary>
    public const string ScriptSourceTag = "procedural-gradient-frames-with-audio";

    private readonly IFrameSource _frameSource;
    private readonly IAudioSource _voiceSource;
    private readonly IAudioSource _bgmSource;
    private readonly int _durationSeconds;
    private readonly int _widthPx;
    private readonly int _heightPx;
    private readonly int _fps;
    private readonly string _outputDirectory;

    public TierAVoicedBgmLabProducer(
        IFrameSource? frameSource = null,
        IAudioSource? voiceSource = null,
        IAudioSource? bgmSource = null,
        int durationSeconds = 2,
        int widthPx = 480,
        int heightPx = 270,
        int fps = 24,
        string? outputDirectory = null)
    {
        _frameSource = frameSource ?? new ProceduralGradientFrameSource();
        _voiceSource = voiceSource ?? new ProceduralSineAudioSource(AudioRole.Voice);
        _bgmSource = bgmSource ?? new ProceduralSineAudioSource(AudioRole.Bgm);
        _durationSeconds = durationSeconds;
        _widthPx = widthPx;
        _heightPx = heightPx;
        _fps = fps;
        _outputDirectory = outputDirectory
            ?? System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "bcp-cinema-lab");
    }

    public RenderSlice Produce(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(assetSlice);
        ArgumentNullException.ThrowIfNull(seed);

        var frame = _frameSource.Produce(seed, _widthPx, _heightPx);
        if (frame.FramePaths.IsDefaultOrEmpty)
        {
            throw new InvalidOperationException(
                $"{Ns}.empty-frame-source.seed={seed}");
        }

        int durationMs = _durationSeconds * 1000;
        var voice = _voiceSource.Produce(seed, durationMs);
        var bgm = _bgmSource.Produce(seed, durationMs);

        // Plan the silent video invocation (would produce the .mp4
        // that the mux step consumes). We hash its argv into the
        // manifest so changing video-side params breaks the hash.
        var videoInvocation = FfmpegKenBurnsImagePlanner.Plan(
            seed: seed,
            inputImagePath: frame.FramePaths[0],
            durationSeconds: _durationSeconds,
            widthPx: _widthPx,
            heightPx: _heightPx,
            fps: _fps,
            outputDirectory: _outputDirectory);

        // Plan the mux invocation. The silent video path is what
        // ffmpeg WOULD produce if the silent-video invocation were
        // spawned — we don't need the file to exist at Produce()
        // time for the manifest, but the mux planner verifies it
        // does. So we plan over a synthetic path NOT verified by
        // the mux planner here; instead, the mux planner is
        // exercised end-to-end by the RUN_FFMPEG_LAB=1 test.
        //
        // For the manifest, we compute the mux argv via a string-
        // template that mirrors FfmpegMuxPlanner output exactly
        // (same arg order, same filter, same flags). Keeping this
        // in-house avoids needing to materialize the silent video
        // during Produce() — that's the explicit charter §12
        // boundary between "plan + hash" (Produce) and "real spawn"
        // (gated test).
        var silentVideoVirtualPath = System.IO.Path.Combine(
            _outputDirectory, videoInvocation.OutputFileName);
        var muxFilter =
            $"[1:a]volume={FfmpegMuxPlanner.VoiceVolume}[v];" +
            $"[2:a]volume={FfmpegMuxPlanner.BgmVolume}[b];" +
            "[v][b]amix=inputs=2:duration=first[a]";
        var muxArgvJoined = string.Join('\u001F',
            "-y", "-nostdin", "-hide_banner",
            "-loglevel", "error",
            "-fflags", "+bitexact",
            "-flags:v", "+bitexact",
            "-flags:a", "+bitexact",
            "-i", silentVideoVirtualPath,
            "-i", voice.FilePath,
            "-i", bgm.FilePath,
            "-filter_complex", muxFilter,
            "-map", "0:v", "-map", "[a]",
            "-c:v", "copy", "-c:a", "aac",
            "-shortest",
            "-t", _durationSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture));

        var videoArgvJoined = string.Join('\u001F', videoInvocation.Args);

        var inputBytes = Encoding.UTF8.GetBytes(
            $"producer={ProducerVersion}|" +
            $"trace={bundle.TraceId.Value}|" +
            $"field={bundle.FieldHashHex}|" +
            $"symbol={bundle.SymbolHashHex}|" +
            $"world={bundle.WorldTickHashHex}|" +
            $"tensor={bundle.TensorHashHex}|" +
            $"beat={bundle.BeatHashHex}|" +
            $"music={bundle.MusicHashHex}|" +
            $"assets={assetSlice.ResolutionTraceHashHex}|" +
            $"seed={seed}|" +
            $"frame={frame.ContentHashHex}|" +
            $"voice={voice.ContentHashHex}|" +
            $"bgm={bgm.ContentHashHex}|" +
            $"video-argv={videoArgvJoined}|" +
            $"mux-argv={muxArgvJoined}");
        var manifestHashHex = Convert.ToHexString(
            Blake2bHash.Hash(inputBytes, 32).Digest);
        var muxArgvHashHex = Convert.ToHexString(
            Blake2bHash.Hash(
                Encoding.UTF8.GetBytes(muxArgvJoined), 32).Digest);

        return new RenderSlice(
            TraceId: bundle.TraceId,
            Engine: EngineName,
            ScriptSource: ScriptSourceTag,
            CharacterBlends: ImmutableArray<string>.Empty,
            HdriEnv: $"{Ns}.no-hdri.tier-a",
            CyclesShotIndices: ImmutableArray<int>.Empty,
            ManifestJsonHex: manifestHashHex,
            Reason:
                $"{Ns}.produce.trace={bundle.TraceId.Value}." +
                $"seed={seed}.fps={_fps}.dur={_durationSeconds}." +
                $"dim={_widthPx}x{_heightPx}." +
                $"frame-prefix={frame.ContentHashHex[..8]}." +
                $"voice-prefix={voice.ContentHashHex[..8]}." +
                $"bgm-prefix={bgm.ContentHashHex[..8]}." +
                $"mux-argv-hash={muxArgvHashHex[..8]}." +
                $"manifest-prefix={manifestHashHex[..8]}." +
                $"producer={ProducerVersion}.fake=false");
    }
}
