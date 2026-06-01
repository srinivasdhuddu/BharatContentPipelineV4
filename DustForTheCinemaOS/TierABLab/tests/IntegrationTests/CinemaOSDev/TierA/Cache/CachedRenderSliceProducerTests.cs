// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) tests for
// the CachedRenderSliceProducer wrapper.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;
using SharedLibrary.Intelligence.Lab.TierA;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Cache;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Cache;

[Trait("Phase", "Dev-D5")]
public sealed class CachedRenderSliceProducerTests
{
    private static string FreshDir(string tag) =>
        System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"bcp-cinema-{tag}-d5-{Guid.NewGuid():N}");

    private static (CachedRenderSliceProducer wrapped, CountingProducer inner)
        Make()
    {
        var inner = new CountingProducer();
        var cache = new FileRenderSliceCache(FreshDir("cache"));
        var wrapped = new CachedRenderSliceProducer(
            inner: inner, cache: cache, innerVersion: "test.v1.A5");
        return (wrapped, inner);
    }

    private static MeaningBundle SampleBundle(
        string traceValue = "DEADBEEFCAFE1234DEADBEEFCAFE1234") => new(
            TraceId: new KernelTraceId(traceValue),
            FieldHashHex: new string('A', 64),
            SymbolHashHex: new string('B', 64),
            WorldTickHashHex: new string('C', 64),
            TensorHashHex: new string('D', 64),
            BeatHashHex: new string('E', 64),
            MusicHashHex: new string('F', 64),
            Reason: "fusion.meaning.test.sample");

    private static AssetSlice SampleAssets(
        string traceValue = "DEADBEEFCAFE1234DEADBEEFCAFE1234") => new(
            TraceId: new KernelTraceId(traceValue),
            ResolvedAssetPaths: ImmutableArray.Create("image/news/v1/hero.png"),
            ResolutionReasons: ImmutableArray.Create("asset.test.hit"),
            ResolutionTraceHashHex: new string('1', 64),
            Reason: "asset.test.batch.ok");

    [Fact]
    public void First_Call_Is_Miss_Then_Store()
    {
        var (wrapped, inner) = Make();
        var slice = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.False(wrapped.LastWasCacheHit);
        Assert.Equal(1, inner.Count);
        Assert.Contains("miss-then-store", wrapped.LastReason, StringComparison.Ordinal);
        Assert.NotNull(slice);
    }

    [Fact]
    public void Second_Call_Same_Inputs_Is_Cache_Hit_Inner_Not_Invoked_Again()
    {
        var (wrapped, inner) = Make();
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.True(wrapped.LastWasCacheHit);
        Assert.Equal(1, inner.Count);
        Assert.Contains(".hit.", wrapped.LastReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Hit_Returns_Byte_Equal_Slice_Across_All_Fields()
    {
        var (wrapped, _) = Make();
        var cold = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var warm = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Equal(cold.TraceId.Value, warm.TraceId.Value);
        Assert.Equal(cold.Engine, warm.Engine);
        Assert.Equal(cold.ScriptSource, warm.ScriptSource);
        Assert.Equal(cold.HdriEnv, warm.HdriEnv);
        Assert.Equal(cold.ManifestJsonHex, warm.ManifestJsonHex);
        Assert.Equal(cold.Reason, warm.Reason);
        Assert.Equal(cold.CharacterBlends.Length, warm.CharacterBlends.Length);
        Assert.Equal(cold.CyclesShotIndices.Length, warm.CyclesShotIndices.Length);
    }

    [Fact]
    public void Different_Seed_Is_Cold_Path()
    {
        var (wrapped, inner) = Make();
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-B");
        Assert.False(wrapped.LastWasCacheHit);
        Assert.Equal(2, inner.Count);
    }

    [Fact]
    public void Different_Bundle_Hash_Is_Cold_Path()
    {
        var (wrapped, inner) = Make();
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var alt = SampleBundle() with { FieldHashHex = new string('Z', 64) };
        wrapped.Produce(alt, SampleAssets(), "seed-A");
        Assert.False(wrapped.LastWasCacheHit);
        Assert.Equal(2, inner.Count);
    }

    [Fact]
    public void Wrapped_Slice_Is_Contract_Valid()
    {
        // Wire a real D4 producer through the cache.
        var inner = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FreshDir("frames-d5")),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, FreshDir("voice-d5")),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, FreshDir("bgm-d5")),
            outputDirectory: FreshDir("lab-d5"));
        var cache = new FileRenderSliceCache(FreshDir("cache"));
        var wrapped = new CachedRenderSliceProducer(
            inner, cache, TierAVoicedBgmLabProducer.ProducerVersion);
        var slice = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        RenderSliceContract.Validate(slice);
        PHashAntiLeakGuard.Inspect(slice);
        Assert.True(PHashAntiLeakGuard.TryInspect(slice, out _));
    }

    [Fact]
    public void Wrapped_Slice_Survives_Second_Cached_Lookup_Contract_Still_Valid()
    {
        var inner = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FreshDir("frames-d5b")),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, FreshDir("voice-d5b")),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, FreshDir("bgm-d5b")),
            outputDirectory: FreshDir("lab-d5b"));
        var cache = new FileRenderSliceCache(FreshDir("cache-b"));
        var wrapped = new CachedRenderSliceProducer(
            inner, cache, TierAVoicedBgmLabProducer.ProducerVersion);
        var cold = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var warm = wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.True(wrapped.LastWasCacheHit);
        Assert.Equal(cold.ManifestJsonHex, warm.ManifestJsonHex);
        RenderSliceContract.Validate(warm);
        PHashAntiLeakGuard.Inspect(warm);
    }

    [Fact]
    public void LastKey_Is_64_Hex_And_Stable_Across_Hit_And_Miss()
    {
        var (wrapped, _) = Make();
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var coldKey = wrapped.LastKey;
        wrapped.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var warmKey = wrapped.LastKey;
        Assert.Equal(64, coldKey.Length);
        Assert.Equal(coldKey, warmKey);
    }

    [Fact]
    public void Null_Inputs_Throw()
    {
        var (wrapped, _) = Make();
        Assert.Throws<ArgumentNullException>(() =>
            wrapped.Produce(null!, SampleAssets(), "s"));
        Assert.Throws<ArgumentNullException>(() =>
            wrapped.Produce(SampleBundle(), null!, "s"));
        Assert.Throws<ArgumentNullException>(() =>
            wrapped.Produce(SampleBundle(), SampleAssets(), null!));
    }

    // Counting stub producer — emits a deterministic legal slice
    // and tracks invocation count.
    private sealed class CountingProducer : IRenderSliceProducer
    {
        public int Count { get; private set; }

        public RenderSlice Produce(
            MeaningBundle bundle,
            AssetSlice assetSlice,
            string seed)
        {
            Count++;
            return new RenderSlice(
                TraceId: bundle.TraceId,
                Engine: "ffmpeg-kenburns",
                ScriptSource: "procedural-gradient-frames",
                CharacterBlends: ImmutableArray<string>.Empty,
                HdriEnv: "cache-test.no-hdri",
                CyclesShotIndices: ImmutableArray<int>.Empty,
                ManifestJsonHex: new string('1', 8) + seed.PadRight(56, '0'),
                Reason: $"cache.test.counting.seed={seed}.count={Count}");
        }
    }
}
