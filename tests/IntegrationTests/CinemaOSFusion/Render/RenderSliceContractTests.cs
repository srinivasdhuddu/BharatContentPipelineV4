// Bharat Cinema OS · Fusion F4 tests — IRenderSliceProducer
// contract + FakeRenderSliceProducer behaviour.
//
// Filter: --filter "FullyQualifiedName~CinemaOSFusion.Render".

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.Render;

[Trait("Phase", "Master-F4")]
public sealed class RenderSliceContractTests
{
    private static MeaningBundle SampleBundle() =>
        new(
            TraceId: new KernelTraceId("DEADBEEFCAFE1234DEADBEEFCAFE1234"),
            FieldHashHex: "FHASH",
            SymbolHashHex: "SHASH",
            WorldTickHashHex: "WHASH",
            TensorHashHex: "THASH",
            BeatHashHex: "BHASH",
            MusicHashHex: "MHASH",
            Reason: "cinema.fusion.meaning.test.bundle");

    private static AssetSlice SampleAssets() =>
        new(
            TraceId: new KernelTraceId("DEADBEEFCAFE1234DEADBEEFCAFE1234"),
            ResolvedAssetPaths: ImmutableArray.Create(
                "assets/rig/krishna/v1/rig.blend",
                "assets/rig/arjuna/v1/rig.blend",
                "assets/env_hdri/dawn-grief-0001/v1/env.hdr",
                "assets/vfx/rain/v1/rain.blend"),
            ResolutionReasons:
                ImmutableArray.Create("asset.librarian.batch.ok"),
            ResolutionTraceHashHex: "AAAA",
            Reason: "asset.librarian.batch.test");

    // ---- 1. Fake producer is deterministic ----------------------------

    [Fact]
    public void FakeProducer_Is_Deterministic_For_Same_Input()
    {
        var p = new FakeRenderSliceProducer();
        var a = p.Produce(SampleBundle(), SampleAssets(), "seed-1");
        var b = p.Produce(SampleBundle(), SampleAssets(), "seed-1");

        Assert.Equal(a.Engine, b.Engine);
        Assert.Equal(a.ScriptSource, b.ScriptSource);
        Assert.Equal(a.HdriEnv, b.HdriEnv);
        Assert.Equal(a.ManifestJsonHex, b.ManifestJsonHex);
        Assert.True(a.CharacterBlends.SequenceEqual(b.CharacterBlends));
        Assert.True(a.CyclesShotIndices.SequenceEqual(b.CyclesShotIndices));
    }

    // ---- 2. Different seed → different manifest -----------------------

    [Fact]
    public void FakeProducer_Manifest_Changes_With_Seed()
    {
        var p = new FakeRenderSliceProducer();
        var a = p.Produce(SampleBundle(), SampleAssets(), "seed-A");
        var b = p.Produce(SampleBundle(), SampleAssets(), "seed-B");

        Assert.NotEqual(a.ManifestJsonHex, b.ManifestJsonHex);
    }

    // ---- 3. Fake manifest carries the shipped-fake sentinel -----------

    [Fact]
    public void FakeProducer_Manifest_Begins_With_Shipped_Fake_Sentinel()
    {
        var p = new FakeRenderSliceProducer();
        var slice = p.Produce(SampleBundle(), SampleAssets(), "seed-1");

        Assert.StartsWith(
            FakeRenderSliceProducer.ShippedFakeSentinelHex,
            slice.ManifestJsonHex);
    }

    // ---- 4. Contract validates the legal engine + script source ------

    [Fact]
    public void Validate_Accepts_Legal_Slice()
    {
        var p = new FakeRenderSliceProducer();
        var slice = p.Produce(SampleBundle(), SampleAssets(), "seed-1");

        // Should NOT throw.
        RenderSliceContract.Validate(slice);
    }

    // ---- 5. Contract refuses any other engine -------------------------

    [Fact]
    public void Validate_Throws_On_Illegal_Engine()
    {
        var p = new FakeRenderSliceProducer();
        var legal = p.Produce(SampleBundle(), SampleAssets(), "seed-1");
        var illegal = legal with { Engine = "Cycles-CUDA" };

        Assert.Throws<InvalidOperationException>(
            () => RenderSliceContract.Validate(illegal));
    }

    // ---- 6. Contract refuses any other script source -----------------

    [Fact]
    public void Validate_Throws_On_Illegal_ScriptSource()
    {
        var p = new FakeRenderSliceProducer();
        var legal = p.Produce(SampleBundle(), SampleAssets(), "seed-1");
        var illegal = legal with { ScriptSource = "random-llm" };

        Assert.Throws<InvalidOperationException>(
            () => RenderSliceContract.Validate(illegal));
    }

    // ---- 7. Character blends are sorted ordinally --------------------

    [Fact]
    public void Fake_Blends_Are_Sorted_Ordinally()
    {
        var p = new FakeRenderSliceProducer();
        var slice = p.Produce(SampleBundle(), SampleAssets(), "seed-1");

        for (var i = 1; i < slice.CharacterBlends.Length; i++)
        {
            Assert.True(
                StringComparer.Ordinal.Compare(
                    slice.CharacterBlends[i],
                    slice.CharacterBlends[i - 1]) >= 0);
        }
    }

    // ---- 8. Empty asset list → defaulted HDRI sentinel ---------------

    [Fact]
    public void Fake_Hdri_Defaults_When_No_EnvHdri_Resolved()
    {
        var p = new FakeRenderSliceProducer();
        var bundle = SampleBundle();
        var emptyAssets = new AssetSlice(
            TraceId: bundle.TraceId,
            ResolvedAssetPaths: ImmutableArray<string>.Empty,
            ResolutionReasons: ImmutableArray<string>.Empty,
            ResolutionTraceHashHex: "BBBB",
            Reason: "asset.librarian.batch.test.empty");

        var slice = p.Produce(bundle, emptyAssets, "seed-1");
        Assert.Equal("env_hdri/__fake_default__", slice.HdriEnv);
        Assert.Empty(slice.CharacterBlends);
    }

    // ---- 9. Reason echoes Ns + trace id ------------------------------

    [Fact]
    public void Fake_Reason_Echoes_Ns_And_Trace()
    {
        var p = new FakeRenderSliceProducer();
        var slice = p.Produce(SampleBundle(), SampleAssets(), "seed-1");

        Assert.StartsWith(
            FakeRenderSliceProducer.Ns + ".produce.", slice.Reason);
        Assert.Contains(
            "trace=DEADBEEFCAFE1234DEADBEEFCAFE1234", slice.Reason);
    }
}
