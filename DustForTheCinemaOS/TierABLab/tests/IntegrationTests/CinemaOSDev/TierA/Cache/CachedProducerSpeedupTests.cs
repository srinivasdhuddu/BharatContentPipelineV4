// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) — gated
// speedup test. Cached re-run MUST be ≥ 3× faster than cold on
// the D4 voiced+BGM producer with 1000 ms audio (the work is
// measurable: sine PCM generation + WAV header writes for two
// audio tracks + procedural frame + manifest hashing).
//
// Skipped unless RUN_CACHE_LAB=1. Charter §11 pattern: insulates
// CI from host I/O variance.

using System.Collections.Immutable;
using System.Diagnostics;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Cache;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Cache;

[Trait("Phase", "Dev-D5")]
public sealed class CachedProducerSpeedupTests
{
    private static bool ShouldRun() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RUN_CACHE_LAB"),
            "1",
            StringComparison.Ordinal);

    private static string FreshDir(string tag) =>
        System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"bcp-cinema-{tag}-d5-{Guid.NewGuid():N}");

    private static MeaningBundle SampleBundle() => new(
        TraceId: new KernelTraceId("SPEEDUP-D5-TRACE"),
        FieldHashHex: new string('A', 64),
        SymbolHashHex: new string('B', 64),
        WorldTickHashHex: new string('C', 64),
        TensorHashHex: new string('D', 64),
        BeatHashHex: new string('E', 64),
        MusicHashHex: new string('F', 64),
        Reason: "speedup.bundle");

    private static AssetSlice SampleAssets() => new(
        TraceId: new KernelTraceId("SPEEDUP-D5-TRACE"),
        ResolvedAssetPaths: ImmutableArray.Create("image/news/v1/hero.png"),
        ResolutionReasons: ImmutableArray.Create("asset.test.hit"),
        ResolutionTraceHashHex: new string('1', 64),
        Reason: "asset.speedup.batch.ok");

    [Fact]
    public void Warm_Run_Is_At_Least_3x_Faster_Than_Cold_On_D4_Voiced_Bgm()
    {
        if (!ShouldRun())
        {
            return; // gated
        }

        var inner = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FreshDir("frames")),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, FreshDir("voice")),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, FreshDir("bgm")),
            durationSeconds: 6,
            widthPx: 1280, heightPx: 720, fps: 30,
            outputDirectory: FreshDir("lab"));
        var cache = new FileRenderSliceCache(FreshDir("cache"));
        var wrapped = new CachedRenderSliceProducer(
            inner, cache, TierAVoicedBgmLabProducer.ProducerVersion);

        // JIT-warm both the cold path AND the cache file read path
        // with unrelated bundles so the measurement is fair.
        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('Z', 64) },
            SampleAssets(), "warmup-cold-1");
        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('Y', 64) },
            SampleAssets(), "warmup-cold-2");
        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('Y', 64) },
            SampleAssets(), "warmup-cold-2"); // JITs warm/file-read

        var cold = Stopwatch.StartNew();
        var coldSlice = wrapped.Produce(SampleBundle(), SampleAssets(), "speedup-d5");
        cold.Stop();
        Assert.False(wrapped.LastWasCacheHit);

        var warm = Stopwatch.StartNew();
        var warmSlice = wrapped.Produce(SampleBundle(), SampleAssets(), "speedup-d5");
        warm.Stop();
        Assert.True(wrapped.LastWasCacheHit);

        Assert.Equal(coldSlice.ManifestJsonHex, warmSlice.ManifestJsonHex);

        double ratio = (double)cold.ElapsedTicks / Math.Max(1, warm.ElapsedTicks);
        Assert.True(ratio >= 3.0,
            $"Expected warm ≥ 3× faster than cold. " +
            $"cold={cold.Elapsed.TotalMilliseconds:F2}ms " +
            $"warm={warm.Elapsed.TotalMilliseconds:F2}ms " +
            $"ratio={ratio:F2}x");
    }

    [Fact]
    public void Warm_Run_Is_At_Least_3x_Faster_On_D3_Frame_Sourced()
    {
        if (!ShouldRun())
        {
            return; // gated
        }

        var inner = new TierAFrameSourcedLabProducer(
            frameSource: new ProceduralGradientFrameSource(FreshDir("frames-fs")),
            durationSeconds: 6,
            widthPx: 1280, heightPx: 720, fps: 30,
            outputDirectory: FreshDir("lab-fs"));
        var cache = new FileRenderSliceCache(FreshDir("cache-fs"));
        var wrapped = new CachedRenderSliceProducer(
            inner, cache, TierAFrameSourcedLabProducer.ProducerVersion);

        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('Y', 64) },
            SampleAssets(), "warmup-cold-1");
        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('X', 64) },
            SampleAssets(), "warmup-cold-2");
        wrapped.Produce(SampleBundle() with { FieldHashHex = new string('X', 64) },
            SampleAssets(), "warmup-cold-2");

        var cold = Stopwatch.StartNew();
        var coldSlice = wrapped.Produce(SampleBundle(), SampleAssets(), "speedup-d3");
        cold.Stop();
        Assert.False(wrapped.LastWasCacheHit);

        var warm = Stopwatch.StartNew();
        var warmSlice = wrapped.Produce(SampleBundle(), SampleAssets(), "speedup-d3");
        warm.Stop();
        Assert.True(wrapped.LastWasCacheHit);

        Assert.Equal(coldSlice.ManifestJsonHex, warmSlice.ManifestJsonHex);

        double ratio = (double)cold.ElapsedTicks / Math.Max(1, warm.ElapsedTicks);
        Assert.True(ratio >= 3.0,
            $"Expected warm ≥ 3× faster than cold (D3). " +
            $"cold={cold.Elapsed.TotalMilliseconds:F2}ms " +
            $"warm={warm.Elapsed.TotalMilliseconds:F2}ms " +
            $"ratio={ratio:F2}x");
    }
}
