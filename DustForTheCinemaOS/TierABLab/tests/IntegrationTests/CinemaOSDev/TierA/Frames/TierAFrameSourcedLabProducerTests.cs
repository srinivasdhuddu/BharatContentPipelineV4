// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) tests for the
// TierAFrameSourcedLabProducer.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;
using SharedLibrary.Intelligence.Lab.TierA;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Frames;

[Trait("Phase", "Dev-D3")]
public sealed class TierAFrameSourcedLabProducerTests
{
    private const string FramesDir = "C:/temp/bcp-cinema-frames-prod";
    private const string OutDir = "C:/temp/bcp-cinema-lab-prod";

    private static TierAFrameSourcedLabProducer Make() =>
        new(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            outputDirectory: OutDir);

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
            ResolvedAssetPaths: ImmutableArray.Create("image/news/v1/hero.png"),
            ResolutionReasons: ImmutableArray.Create("asset.test.hit"),
            ResolutionTraceHashHex: new string('1', 64),
            Reason: "asset.test.batch.ok");

    [Fact]
    public void Produce_Slice_Is_Contract_Valid_Engine_Still_Legal()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        RenderSliceContract.Validate(slice);
        Assert.Equal(TierAFrameSourcedLabProducer.EngineName, slice.Engine);
        Assert.Contains(slice.Engine, RenderSliceContract.LegalEngines);
    }

    [Fact]
    public void Produce_ScriptSource_Is_Honest_Procedural_Gradient_Tag()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Equal(
            TierAFrameSourcedLabProducer.ScriptSourceTag,
            slice.ScriptSource);
        Assert.Equal("procedural-gradient-frames", slice.ScriptSource);
    }

    [Fact]
    public void Produce_Manifest_Is_Deterministic()
    {
        var s1 = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        var s2 = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Equal(s1.ManifestJsonHex, s2.ManifestJsonHex);
        Assert.Equal(s1.Reason, s2.Reason);
    }

    [Fact]
    public void Produce_Different_Seeds_Different_Manifest()
    {
        var s1 = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        var s2 = Make().Produce(SampleBundle(), SampleAssets(), "seed-B");
        Assert.NotEqual(s1.ManifestJsonHex, s2.ManifestJsonHex);
    }

    [Fact]
    public void Produce_Manifest_Never_Starts_With_Sentinels()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.False(slice.ManifestJsonHex.StartsWith(
            FakeRenderSliceProducer.ShippedFakeSentinelHex,
            StringComparison.Ordinal));
        Assert.False(slice.ManifestJsonHex.StartsWith(
            CinemaFusionOrchestrator.FrozenSentinelHex,
            StringComparison.Ordinal));
    }

    [Fact]
    public void Produce_Slice_Passes_PHash_Anti_Leak_Guard()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        PHashAntiLeakGuard.Inspect(slice);
        Assert.True(PHashAntiLeakGuard.TryInspect(slice, out var reason));
        Assert.Contains(PHashAntiLeakGuard.Ns, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Slice_Is_Tier_A_Shape()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Empty(slice.CharacterBlends);
        Assert.Empty(slice.CyclesShotIndices);
    }

    [Fact]
    public void Produce_Reason_Carries_Frame_Prefix_And_Producer_Version()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Contains(TierAFrameSourcedLabProducer.Ns, slice.Reason, StringComparison.Ordinal);
        Assert.Contains("frame-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("argv-hash=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("manifest-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains(
            TierAFrameSourcedLabProducer.ProducerVersion,
            slice.Reason, StringComparison.Ordinal);
        Assert.Contains("fake=false", slice.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Tampered_Frame_Would_Break_Manifest()
    {
        // Two distinct frame sources writing distinct bytes ⇒
        // distinct ContentHashHex ⇒ distinct manifest. We simulate
        // tampering by using different seeds (which yield different
        // pixel streams) — the manifest divergence proves the
        // ContentHashHex is folded into the canonical input.
        var prodA = new TierAFrameSourcedLabProducer(
            frameSource: new TamperingFrameSource("aaa"),
            outputDirectory: OutDir);
        var prodB = new TierAFrameSourcedLabProducer(
            frameSource: new TamperingFrameSource("bbb"),
            outputDirectory: OutDir);
        // Use the SAME seed so only the frame content differs.
        var sA = prodA.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var sB = prodB.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.NotEqual(sA.ManifestJsonHex, sB.ManifestJsonHex);
    }

    [Fact]
    public void Produce_Rejects_Empty_Frame_Source()
    {
        var prod = new TierAFrameSourcedLabProducer(
            frameSource: new EmptyFrameSource(),
            outputDirectory: OutDir);
        Assert.Throws<InvalidOperationException>(() =>
            prod.Produce(SampleBundle(), SampleAssets(), "seed-A"));
    }

    // Helpers — fake frame sources used only by these two tests.
    private sealed class TamperingFrameSource(string fakeContent) : IFrameSource
    {
        public FrameSourceResult Produce(string seed, int widthPx, int heightPx)
        {
            var dir = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "bcp-cinema-tamper");
            System.IO.Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, $"tamper-{fakeContent}.ppm");
            // Tiny valid PPM so the planner's File.Exists guard passes.
            var header = System.Text.Encoding.ASCII.GetBytes("P6\n2 2\n255\n");
            var px = new byte[12];
            using var fs = System.IO.File.Create(path);
            fs.Write(header, 0, header.Length);
            fs.Write(px, 0, px.Length);
            // Content hash differs by fakeContent (the parameter).
            var hashHex = SharedLibrary.Intelligence.VideoLab.Blake2bHash
                .Hash(System.Text.Encoding.UTF8.GetBytes(fakeContent), 32).Digest;
            return new FrameSourceResult(
                ImmutableArray.Create(path),
                Convert.ToHexString(hashHex),
                $"tamper.{fakeContent}");
        }
    }

    private sealed class EmptyFrameSource : IFrameSource
    {
        public FrameSourceResult Produce(string seed, int widthPx, int heightPx) =>
            new(ImmutableArray<string>.Empty, new string('0', 64), "empty");
    }
}
