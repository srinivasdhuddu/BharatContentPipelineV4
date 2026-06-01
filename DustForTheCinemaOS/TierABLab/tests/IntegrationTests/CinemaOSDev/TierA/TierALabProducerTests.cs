// Bharat Cinema OS · Stage-1 Development · E1.A1 (D1) tests for the
// Tier-A Lab-Surface producer.
//
// Filter: --filter "FullyQualifiedName~CinemaOSDev.TierA".

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.Guard;
using SharedLibrary.Intelligence.Lab.TierA;

namespace IntegrationTests.CinemaOSDev.TierA;

[Trait("Phase", "Dev-D1")]
public sealed class TierALabProducerTests
{
    // ---- Fixture --------------------------------------------------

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
                "image/news/v1/hero.png",
                "voice/hi-IN/v1/narrator.wav"),
            ResolutionReasons: ImmutableArray.Create(
                "asset.librarian.test.hit.image",
                "asset.librarian.test.hit.voice"),
            ResolutionTraceHashHex: new string('1', 64),
            Reason: "asset.test.batch.ok");

    // ---- 1. Produces a contract-valid slice -----------------------

    [Fact]
    public void Produce_Slice_Is_Contract_Valid()
    {
        var producer = new TierALabProducer();
        var slice = producer.Produce(
            SampleBundle(), SampleAssets(), "seed-A");

        // Should NOT throw.
        RenderSliceContract.Validate(slice);
        Assert.Equal(
            RenderSliceContract.LegalEngine, slice.Engine);
        Assert.Contains(
            slice.ScriptSource,
            RenderSliceContract.LegalScriptSources);
    }

    // ---- 2. Manifest hex does NOT carry the F4 fake sentinel -----

    [Fact]
    public void Manifest_Hex_Never_Starts_With_Shipped_Fake_Sentinel()
    {
        var slice = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.False(
            slice.ManifestJsonHex.StartsWith(
                FakeRenderSliceProducer.ShippedFakeSentinelHex,
                StringComparison.Ordinal),
            "Lab producer must never emit shipped-fake sentinel.");
    }

    // ---- 3. Manifest hex does NOT carry the frozen sentinel ------

    [Fact]
    public void Manifest_Hex_Never_Starts_With_Frozen_Sentinel()
    {
        var slice = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.False(
            slice.ManifestJsonHex.StartsWith(
                CinemaFusionOrchestrator.FrozenSentinelHex,
                StringComparison.Ordinal),
            "Lab producer must never emit frozen sentinel.");
    }

    // ---- 4. Determinism: same inputs => byte-equal slice ----------

    [Fact]
    public void Same_Inputs_Produce_Byte_Equal_Manifest_Hex()
    {
        var s1 = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        var s2 = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.Equal(s1.ManifestJsonHex, s2.ManifestJsonHex);
        Assert.Equal(s1.Engine, s2.Engine);
        Assert.Equal(s1.ScriptSource, s2.ScriptSource);
        Assert.Equal(s1.Reason, s2.Reason);
    }

    // ---- 5. Different seed => different manifest hex --------------

    [Fact]
    public void Different_Seed_Changes_Manifest_Hex()
    {
        var s1 = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        var s2 = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-B");
        Assert.NotEqual(s1.ManifestJsonHex, s2.ManifestJsonHex);
    }

    // ---- 6. TraceId threads through every slice field -------------

    [Fact]
    public void Trace_Id_Threads_Through_Slice()
    {
        var bundle = SampleBundle("FEEDFACEFEEDFACEFEEDFACEFEEDFACE");
        var assets = SampleAssets("FEEDFACEFEEDFACEFEEDFACEFEEDFACE");
        var slice = new TierALabProducer().Produce(
            bundle, assets, "seed-A");
        Assert.Equal(bundle.TraceId, slice.TraceId);
        Assert.Contains(bundle.TraceId.Value, slice.Reason);
    }

    // ---- 7. Reason echoes Ns + producer version + fake=false ------

    [Fact]
    public void Reason_Echoes_Ns_And_Producer_Version_And_Honest_Flag()
    {
        var slice = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.StartsWith(
            TierALabProducer.Ns + ".produce.", slice.Reason);
        Assert.Contains(
            TierALabProducer.ProducerVersion, slice.Reason);
        Assert.Contains("fake=false", slice.Reason);
    }

    // ---- 8. Tier-A slice carries empty 3D fields (shape honesty) -

    [Fact]
    public void Tier_A_Slice_Has_Empty_3D_Fields()
    {
        var slice = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        Assert.Empty(slice.CharacterBlends);
        Assert.Empty(slice.CyclesShotIndices);
        Assert.StartsWith(
            TierALabProducer.Ns, slice.HdriEnv);
    }

    // ---- 9. Lab slice passes the new pHash anti-leak guard --------

    [Fact]
    public void Lab_Slice_Passes_PHash_Anti_Leak_Guard()
    {
        var slice = new TierALabProducer().Produce(
            SampleBundle(), SampleAssets(), "seed-A");
        // Should NOT throw.
        PHashAntiLeakGuard.Inspect(slice);
        Assert.True(PHashAntiLeakGuard.TryInspect(slice, out var r));
        Assert.StartsWith(PHashAntiLeakGuard.Ns + ".ok.", r);
    }
}
