// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) tests for
// the deterministic Tier-A Lab pipeline. Asserts:
//   * Resolve is pure: same (story, seed) -> byte-equal bundle + asset hashes.
//   * Different seed flips every bundle hash.
//   * ProduceCached cold-then-warm yields cache hit + byte-equal slice.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Cache;
using SharedLibrary.Intelligence.Lab.TierA.Frames;
using SharedLibrary.Intelligence.Lab.TierA.Stories;

namespace IntegrationTests.CinemaOSDev.TierA.Stories;

[Trait("Phase", "Dev-D6")]
public sealed class TierALabPipelineDeterminismTests
{
    private static string FreshDir(string tag) =>
        System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"bcp-cinema-{tag}-d6-{Guid.NewGuid():N}");

    private static CachedRenderSliceProducer MakeWrapped()
    {
        var inner = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FreshDir("frames")),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, FreshDir("voice")),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, FreshDir("bgm")),
            outputDirectory: FreshDir("lab"));
        var cache = new FileRenderSliceCache(FreshDir("cache"));
        return new CachedRenderSliceProducer(
            inner, cache, TierAVoicedBgmLabProducer.ProducerVersion);
    }

    [Fact]
    public void Resolve_Is_Deterministic_Same_Inputs_Same_Hashes()
    {
        var (b1, a1) = TierALabPipeline.Resolve(TierALabStoryCatalog.T1News, "seed-A");
        var (b2, a2) = TierALabPipeline.Resolve(TierALabStoryCatalog.T1News, "seed-A");
        Assert.Equal(b1.TraceId.Value, b2.TraceId.Value);
        Assert.Equal(b1.FieldHashHex, b2.FieldHashHex);
        Assert.Equal(b1.SymbolHashHex, b2.SymbolHashHex);
        Assert.Equal(b1.WorldTickHashHex, b2.WorldTickHashHex);
        Assert.Equal(b1.TensorHashHex, b2.TensorHashHex);
        Assert.Equal(b1.BeatHashHex, b2.BeatHashHex);
        Assert.Equal(b1.MusicHashHex, b2.MusicHashHex);
        Assert.Equal(a1.ResolutionTraceHashHex, a2.ResolutionTraceHashHex);
    }

    [Fact]
    public void Resolve_Hashes_Are_64_Hex()
    {
        var (b, a) = TierALabPipeline.Resolve(TierALabStoryCatalog.T2Devotional, "seed-X");
        foreach (var hex in new[] {
            b.FieldHashHex, b.SymbolHashHex, b.WorldTickHashHex,
            b.TensorHashHex, b.BeatHashHex, b.MusicHashHex,
            a.ResolutionTraceHashHex, b.TraceId.Value })
        {
            Assert.Equal(64, hex.Length);
        }
    }

    [Fact]
    public void Resolve_Different_Seed_Flips_Every_Bundle_Hash()
    {
        var (b1, _) = TierALabPipeline.Resolve(TierALabStoryCatalog.T1News, "seed-A");
        var (b2, _) = TierALabPipeline.Resolve(TierALabStoryCatalog.T1News, "seed-B");
        Assert.NotEqual(b1.TraceId.Value, b2.TraceId.Value);
        Assert.NotEqual(b1.FieldHashHex, b2.FieldHashHex);
        Assert.NotEqual(b1.SymbolHashHex, b2.SymbolHashHex);
        Assert.NotEqual(b1.WorldTickHashHex, b2.WorldTickHashHex);
        Assert.NotEqual(b1.TensorHashHex, b2.TensorHashHex);
        Assert.NotEqual(b1.BeatHashHex, b2.BeatHashHex);
        Assert.NotEqual(b1.MusicHashHex, b2.MusicHashHex);
    }

    [Fact]
    public void Resolve_Different_Story_Flips_Bundle_Hashes()
    {
        var (b1, _) = TierALabPipeline.Resolve(TierALabStoryCatalog.T1News, "seed-A");
        var (b2, _) = TierALabPipeline.Resolve(TierALabStoryCatalog.T2Devotional, "seed-A");
        Assert.NotEqual(b1.TraceId.Value, b2.TraceId.Value);
        Assert.NotEqual(b1.FieldHashHex, b2.FieldHashHex);
        Assert.NotEqual(b1.BeatHashHex, b2.BeatHashHex);
    }

    [Fact]
    public void ProduceCached_Cold_Then_Warm_Hits_Cache_With_Byte_Equal_Slice()
    {
        var wrapped = MakeWrapped();
        var cold = TierALabPipeline.ProduceCached(
            TierALabStoryCatalog.T1News, "seed-d6", wrapped);
        Assert.False(wrapped.LastWasCacheHit);
        var warm = TierALabPipeline.ProduceCached(
            TierALabStoryCatalog.T1News, "seed-d6", wrapped);
        Assert.True(wrapped.LastWasCacheHit);
        Assert.Equal(cold.ManifestJsonHex, warm.ManifestJsonHex);
        Assert.Equal(cold.Engine, warm.Engine);
        Assert.Equal(cold.ScriptSource, warm.ScriptSource);
    }

    [Fact]
    public void ProduceCached_Different_Story_Is_Cold_Path()
    {
        var wrapped = MakeWrapped();
        TierALabPipeline.ProduceCached(
            TierALabStoryCatalog.T1News, "seed-d6", wrapped);
        TierALabPipeline.ProduceCached(
            TierALabStoryCatalog.T2Devotional, "seed-d6", wrapped);
        Assert.False(wrapped.LastWasCacheHit);
    }

    [Fact]
    public void ProduceCached_Slice_Is_Contract_Valid_And_Anti_Leak_Clean()
    {
        var wrapped = MakeWrapped();
        var slice = TierALabPipeline.ProduceCached(
            TierALabStoryCatalog.T3Motivational, "seed-d6", wrapped);
        RenderSliceContract.Validate(slice);
        Assert.Equal("ffmpeg-kenburns", slice.Engine);
        Assert.Equal("procedural-gradient-frames-with-audio", slice.ScriptSource);
    }

    [Fact]
    public void Resolve_Null_Inputs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            TierALabPipeline.Resolve(null!, "seed"));
        Assert.Throws<ArgumentNullException>(() =>
            TierALabPipeline.Resolve(TierALabStoryCatalogTestData.AnyStory, null!));
    }

    [Fact]
    public void ProduceCached_Null_Inputs_Throw()
    {
        var wrapped = MakeWrapped();
        Assert.Throws<ArgumentNullException>(() =>
            TierALabPipeline.ProduceCached(null!, "seed", wrapped));
        Assert.Throws<ArgumentNullException>(() =>
            TierALabPipeline.ProduceCached(TierALabStoryCatalogTestData.AnyStory, null!, wrapped));
        Assert.Throws<ArgumentNullException>(() =>
            TierALabPipeline.ProduceCached(TierALabStoryCatalogTestData.AnyStory, "seed", null!));
    }
}

internal static class TierALabStoryCatalogTestData
{
    public static readonly TierALabStory AnyStory = TierALabStoryCatalog.T1News;
}
