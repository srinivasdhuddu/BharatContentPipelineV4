// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) — Tier-A
// Lab-Surface producer wired to the deterministic ffmpeg ken-burns
// planner.
//
// Charter rules honoured:
//   #4 determinism  : same (bundle, assetSlice, seed) → byte-equal
//                     ManifestJsonHex (planner is pure, hash is
//                     pure, no process spawn happens here).
//   #5 reason-trace : Ns echoed.
//   #7 pure-static-shaped sealed class with no mutable state.
//   #12 honest scope: the producer DOES NOT spawn ffmpeg. It emits
//                     a slice whose manifest is the Blake2b of the
//                     deterministic invocation plan. The real spawn
//                     lives in ProcessFfmpegRunner and is gated by
//                     RUN_FFMPEG_LAB=1 — this keeps the standard
//                     charter regression independent of host
//                     ffmpeg availability while still proving the
//                     plan→spawn seam is real (gated test).

using System.Collections.Immutable;
using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Ffmpeg;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA;

/// <summary>
/// Stage-1 Development Tier-A Lab-Surface producer wired to the
/// real ffmpeg ken-burns invocation planner. Engine =
/// <c>ffmpeg-kenburns</c> (legal under widened
/// <see cref="RenderSliceContract.LegalEngines"/> set).
/// </summary>
public sealed class TierAFfmpegLabProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.lab.ffmpeg";

    /// <summary>Stable producer-version tag baked into the canonical hash.</summary>
    public const string ProducerVersion = "tierA.lab.ffmpeg.v1.A2";

    /// <summary>Engine identifier emitted on the slice.</summary>
    public const string EngineName = "ffmpeg-kenburns";

    private readonly int _durationSeconds;
    private readonly int _widthPx;
    private readonly int _heightPx;
    private readonly int _fps;
    private readonly string _outputDirectory;

    /// <summary>
    /// Defaults to 480x270 @ 24 fps for 2 s — small, fast,
    /// deterministic. Overridable for tests.
    /// </summary>
    public TierAFfmpegLabProducer(
        int durationSeconds = 2,
        int widthPx = 480,
        int heightPx = 270,
        int fps = 24,
        string? outputDirectory = null)
    {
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

        var invocation = FfmpegKenBurnsPlanner.Plan(
            seed: seed,
            durationSeconds: _durationSeconds,
            widthPx: _widthPx,
            heightPx: _heightPx,
            fps: _fps,
            outputDirectory: _outputDirectory);

        // Canonical bytes: producer version + bundle hashes + asset
        // hash + seed + planner argv (joined with U+001F record sep
        // so no arg can collide with a separator) + filter graph.
        var argvJoined = string.Join('\u001F', invocation.Args);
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
            $"filter={invocation.FilterGraph}|" +
            $"argv={argvJoined}");
        var manifestHashHex = Convert.ToHexString(
            Blake2bHash.Hash(inputBytes, 32).Digest);

        // argv-only hash for reason-trace diagnostics (helps tell
        // apart "same seed, different planner" from "same seed,
        // same planner, different bundle" at a glance).
        var argvHashHex = Convert.ToHexString(
            Blake2bHash.Hash(
                Encoding.UTF8.GetBytes(argvJoined), 32).Digest);

        return new RenderSlice(
            TraceId: bundle.TraceId,
            Engine: EngineName,
            ScriptSource: "hardcoded-fallback",
            CharacterBlends: ImmutableArray<string>.Empty,
            HdriEnv: $"{Ns}.no-hdri.tier-a",
            CyclesShotIndices: ImmutableArray<int>.Empty,
            ManifestJsonHex: manifestHashHex,
            Reason:
                $"{Ns}.produce.trace={bundle.TraceId.Value}." +
                $"seed={seed}.fps={_fps}.dur={_durationSeconds}." +
                $"dim={_widthPx}x{_heightPx}." +
                $"argv-hash={argvHashHex[..8]}." +
                $"manifest-prefix={manifestHashHex[..8]}." +
                $"producer={ProducerVersion}.fake=false");
    }
}
