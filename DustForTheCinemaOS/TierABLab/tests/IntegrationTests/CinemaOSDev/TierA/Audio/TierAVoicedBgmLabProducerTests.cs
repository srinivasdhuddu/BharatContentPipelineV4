// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) tests for the
// TierAVoicedBgmLabProducer.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;
using SharedLibrary.Intelligence.Lab.TierA;
using SharedLibrary.Intelligence.Lab.TierA.Audio;
using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Audio;

[Trait("Phase", "Dev-D4")]
public sealed class TierAVoicedBgmLabProducerTests
{
    private const string FramesDir = "C:/temp/bcp-cinema-frames-d4";
    private const string AudioDir = "C:/temp/bcp-cinema-audio-d4";
    private const string OutDir = "C:/temp/bcp-cinema-lab-d4";

    private static TierAVoicedBgmLabProducer Make() =>
        new(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, AudioDir),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, AudioDir),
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
    public void Produce_Slice_Is_Contract_Valid_With_New_ScriptSource()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        RenderSliceContract.Validate(slice);
        Assert.Equal(TierAVoicedBgmLabProducer.EngineName, slice.Engine);
        Assert.Equal(TierAVoicedBgmLabProducer.ScriptSourceTag, slice.ScriptSource);
        Assert.Contains(slice.ScriptSource, RenderSliceContract.LegalScriptSources);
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
    public void Produce_Reason_Carries_All_Three_Content_Prefixes()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Contains(TierAVoicedBgmLabProducer.Ns, slice.Reason, StringComparison.Ordinal);
        Assert.Contains("frame-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("voice-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("bgm-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("mux-argv-hash=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("manifest-prefix=", slice.Reason, StringComparison.Ordinal);
        Assert.Contains("fake=false", slice.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Tampered_Voice_Breaks_Manifest()
    {
        var prodA = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ConstantHashAudioSource("voice-AAA", AudioDir),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, AudioDir),
            outputDirectory: OutDir);
        var prodB = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ConstantHashAudioSource("voice-BBB", AudioDir),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, AudioDir),
            outputDirectory: OutDir);
        var sA = prodA.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var sB = prodB.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.NotEqual(sA.ManifestJsonHex, sB.ManifestJsonHex);
    }

    [Fact]
    public void Produce_Tampered_Bgm_Breaks_Manifest()
    {
        var prodA = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, AudioDir),
            bgmSource: new ConstantHashAudioSource("bgm-AAA", AudioDir),
            outputDirectory: OutDir);
        var prodB = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, AudioDir),
            bgmSource: new ConstantHashAudioSource("bgm-BBB", AudioDir),
            outputDirectory: OutDir);
        var sA = prodA.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var sB = prodB.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.NotEqual(sA.ManifestJsonHex, sB.ManifestJsonHex);
    }

    [Fact]
    public void Produce_Slice_Is_Tier_A_Shape()
    {
        var slice = Make().Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.Empty(slice.CharacterBlends);
        Assert.Empty(slice.CyclesShotIndices);
    }

    [Fact]
    public void Produce_Different_Resolution_Different_Manifest()
    {
        var p1 = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, AudioDir),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, AudioDir),
            durationSeconds: 2, widthPx: 480, heightPx: 270, fps: 24,
            outputDirectory: OutDir);
        var p2 = new TierAVoicedBgmLabProducer(
            frameSource: new ProceduralGradientFrameSource(FramesDir),
            voiceSource: new ProceduralSineAudioSource(AudioRole.Voice, AudioDir),
            bgmSource: new ProceduralSineAudioSource(AudioRole.Bgm, AudioDir),
            durationSeconds: 2, widthPx: 640, heightPx: 360, fps: 24,
            outputDirectory: OutDir);
        var s1 = p1.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var s2 = p2.Produce(SampleBundle(), SampleAssets(), "seed-A");
        Assert.NotEqual(s1.ManifestJsonHex, s2.ManifestJsonHex);
    }

    // Fake source that returns a fixed content hash but writes a
    // valid WAV (so planner File.Exists guard is satisfied).
    private sealed class ConstantHashAudioSource(string tag, string dir) : IAudioSource
    {
        public AudioSourceResult Produce(string seed, int durationMs)
        {
            System.IO.Directory.CreateDirectory(dir);
            var path = System.IO.Path.Combine(dir, $"const-{tag}.wav");
            if (!System.IO.File.Exists(path))
            {
                // Minimal WAV header + 1 sample of silence
                var bytes = new byte[]
                {
                    (byte)'R',(byte)'I',(byte)'F',(byte)'F', 36,0,0,0,
                    (byte)'W',(byte)'A',(byte)'V',(byte)'E',
                    (byte)'f',(byte)'m',(byte)'t',(byte)' ',16,0,0,0,
                    1,0,1,0, 0x40,0x1F,0,0, 0x80,0x3E,0,0,
                    2,0,16,0,
                    (byte)'d',(byte)'a',(byte)'t',(byte)'a', 2,0,0,0, 0,0
                };
                System.IO.File.WriteAllBytes(path, bytes);
            }
            var hashHex = SharedLibrary.Intelligence.VideoLab.Blake2bHash
                .Hash(System.Text.Encoding.UTF8.GetBytes(tag), 32).Digest;
            return new AudioSourceResult(
                path, durationMs, Convert.ToHexString(hashHex), $"const.{tag}");
        }
    }
}
