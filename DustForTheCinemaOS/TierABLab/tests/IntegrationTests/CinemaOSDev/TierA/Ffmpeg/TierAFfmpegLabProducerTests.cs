// Bharat Cinema OS · Stage-1 Development · E1.A2 (D2) tests for the
// TierAFfmpegLabProducer.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;
using SharedLibrary.Intelligence.Lab.TierA;

namespace IntegrationTests.CinemaOSDev.TierA.Ffmpeg;

[Trait("Phase", "Dev-D2")]
public sealed class TierAFfmpegLabProducerTests
{
    private static MeaningBundle SampleBundle(
        string traceValue = "DEADBEEFCAFE1234DEADBEEFCAFE1234") =>
        new(
            TraceId: new KernelTraceId(traceValue),
            FieldHashHex: new string('A', 64),
            SymbolHashHex: new string('B', 64),
            WorldTickHashHex: new string('C', 64),
            TensorHashHex: new string('D', 64),
            BeatHashHex: new string('E', 64),
            MusicHashHex: new string('F', 64),
            Reason: "fusion.meaning.test.sample");

    private static AssetSlice SampleAssets(
        string traceValue = "DEADBEEFCAFE1234DEADBEEFCAFE1234") =>
        new(
            TraceId: new KernelTraceId(traceValue),
            ResolvedAssetPaths: ImmutableArray.Create(
                "image/news/v1/hero.png"),
            ResolutionReasons: ImmutableArray.Create("asset.test.hit"),
            ResolutionTraceHashHex: new string('1', 64),
            Reason: "asset.test.batch.ok");

    [Fact]
    public void Produce_Slice_Is_Contract_Valid_With_Widened_Engine_Set()
    {
        var slice = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        RenderSliceContract.Validate(slice);
        Assert.Equal(TierAFfmpegLabProducer.EngineName, slice.Engine);
        Assert.Contains(slice.Engine, RenderSliceContract.LegalEngines);
    }

    [Fact]
    public void Produce_Manifest_Is_Deterministic()
    {
        var s1 = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        var s2 = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.Equal(s1.ManifestJsonHex, s2.ManifestJsonHex);
        Assert.Equal(s1.Reason, s2.Reason);
    }

    [Fact]
    public void Produce_Different_Seeds_Different_Manifest()
    {
        var s1 = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        var s2 = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-B");
        Assert.NotEqual(s1.ManifestJsonHex, s2.ManifestJsonHex);
    }

    [Fact]
    public void Produce_Manifest_Never_Starts_With_Sentinels()
    {
        var slice = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.False(
            slice.ManifestJsonHex.StartsWith(
                FakeRenderSliceProducer.ShippedFakeSentinelHex,
                StringComparison.Ordinal));
        Assert.False(
            slice.ManifestJsonHex.StartsWith(
                CinemaFusionOrchestrator.FrozenSentinelHex,
                StringComparison.Ordinal));
    }

    [Fact]
    public void Produce_Slice_Passes_PHash_Anti_Leak_Guard()
    {
        var slice = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        // Should not throw.
        PHashAntiLeakGuard.Inspect(slice);
        Assert.True(PHashAntiLeakGuard.TryInspect(slice, out var reason));
        Assert.Contains(PHashAntiLeakGuard.Ns, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Slice_Is_Tier_A_Shape()
    {
        var slice = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.Empty(slice.CharacterBlends);
        Assert.Empty(slice.CyclesShotIndices);
        Assert.Equal(TierAFfmpegLabProducer.EngineName, slice.Engine);
    }

    [Fact]
    public void Produce_Reason_Carries_Ns_And_Argv_Hash()
    {
        var slice = new TierAFfmpegLabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.Contains(TierAFfmpegLabProducer.Ns, slice.Reason, StringComparison.Ordinal);
        Assert.Contains("argv-hash=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("manifest-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("fake=false", slice.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Different_Resolution_Different_Manifest()
    {
        var s1 = new TierAFfmpegLabProducer(2, 480, 270, 24).Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        var s2 = new TierAFfmpegLabProducer(2, 640, 360, 24).Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.NotEqual(s1.ManifestJsonHex, s2.ManifestJsonHex);
    }
}
