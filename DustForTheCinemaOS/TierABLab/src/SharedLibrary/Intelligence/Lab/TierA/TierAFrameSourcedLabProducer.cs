// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — Tier-A
// Lab-Surface producer wired to a real IFrameSource + the
// deterministic image-sourced ffmpeg ken-burns planner.
//
// Charter rules honoured:
//   #4 determinism  : same (bundle, assetSlice, seed) → byte-equal
//                     ManifestJsonHex. The manifest folds in the
//                     FrameSourceResult.ContentHashHex so tampering
//                     with the on-disk frame breaks the slice hash.
//   #5 reason-trace : Ns echoed.
//   #7              : sealed class with no mutable state on the
//                     instance after construction.
//   #12 honest scope: Produce() DOES write the real frame to disk
//                     (real I/O) but DOES NOT spawn ffmpeg. The
//                     real spawn is exercised by the gated
//                     RUN_FFMPEG_LAB=1 end-to-end test, NOT by
//                     this method.

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.Lab.TierA.Frames;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA;

/// <summary>
/// Stage-1 Development Tier-A Lab-Surface producer wired to a real
/// <see cref="IFrameSource"/> and the
/// <see cref="FfmpegKenBurnsImagePlanner"/>. Engine =
/// <c>ffmpeg-kenburns</c> — same legal engine as D2 (no contract
/// widening). ScriptSource = <c>procedural-gradient-frames</c>.
/// </summary>
public sealed class TierAFrameSourcedLabProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.lab.frame-sourced";

    /// <summary>Stable producer-version tag baked into the canonical hash.</summary>
    public const string ProducerVersion = "tierA.lab.frame-sourced.v1.A3";

    /// <summary>Engine identifier emitted on the slice (legal under D2 widening).</summary>
    public const string EngineName = "ffmpeg-kenburns";

    /// <summary>Honest ScriptSource tag — distinct from D2's hardcoded-fallback.</summary>
    public const string ScriptSourceTag = "procedural-gradient-frames";

    private readonly IFrameSource _frameSource;
    private readonly int _durationSeconds;
    private readonly int _widthPx;
    private readonly int _heightPx;
    private readonly int _fps;
    private readonly string _outputDirectory;

    public TierAFrameSourcedLabProducer(
        IFrameSource? frameSource = null,
        int durationSeconds = 2,
        int widthPx = 480,
        int heightPx = 270,
        int fps = 24,
        string? outputDirectory = null)
    {
        _frameSource = frameSource ?? new ProceduralGradientFrameSource();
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

        var invocation = FfmpegKenBurnsImagePlanner.Plan(
            seed: seed,
            inputImagePath: frame.FramePaths[0],
            durationSeconds: _durationSeconds,
            widthPx: _widthPx,
            heightPx: _heightPx,
            fps: _fps,
            outputDirectory: _outputDirectory);

        var argvJoined = string.Join('\u001F', invocation.Args);
        // Canonical bytes commit to: producer version, all bundle
        // hashes, asset hash, seed, frame content hash, filter
        // graph, full argv. A tampered frame breaks the slice hash
        // via frame.ContentHashHex.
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
            $"filter={invocation.FilterGraph}|" +
            $"argv={argvJoined}");
        var manifestHashHex = Convert.ToHexString(
            Blake2bHash.Hash(inputBytes, 32).Digest);
        var argvHashHex = Convert.ToHexString(
            Blake2bHash.Hash(
                Encoding.UTF8.GetBytes(argvJoined), 32).Digest);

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
                $"argv-hash={argvHashHex[..8]}." +
                $"manifest-prefix={manifestHashHex[..8]}." +
                $"producer={ProducerVersion}.fake=false");
    }
}
